using System.Threading.Channels;
using Serilog;
using Simmer.Core.Parrot.Configuration;
using Simmer.Core.Parrot.Types;

namespace Simmer.Core.Parrot.Services;

/// <summary>
/// Background worker pool that processes transcription work items in parallel.
/// Uses Channel&lt;T&gt; for thread-safe producer-consumer pattern with multiple consumers.
/// </summary>
public sealed class TranscriptionBackgroundWorker : IDisposable
{
    private readonly ILogger _logger;
    private readonly ITranscriptionService _transcription;
    private readonly IParrotScoringService _scoring;
    private readonly Channel<TranscriptionWorkItem> _channel;
    private readonly CancellationTokenSource _cts = new();
    private readonly List<Task> _workerTasks = new();
    private readonly int _workerCount;
    private int _activeWorkerCount;
    private bool _isDisposed;
    private bool _isInitialized;

    // Dedicated jury workers - always available, never skip
    private readonly Channel<TranscriptionWorkItem> _juryChannel;
    private readonly List<Task> _juryWorkerTasks = new();
    private const int JuryWorkerCount = 2;
    private int _activeJuryWorkerCount;

    /// <summary>
    /// Raised when transcription starts for a window.
    /// </summary>
    public event EventHandler<TranscriptionStartedEventArgs>? TranscriptionStarted;

    /// <summary>
    /// Raised when a transcription is completed and scored.
    /// </summary>
    public event EventHandler<TranscriptionCompletedEventArgs>? TranscriptionCompleted;

    /// <summary>
    /// Raised when an error occurs during transcription.
    /// </summary>
    public event EventHandler<TranscriptionErrorEventArgs>? TranscriptionError;

    // Workers share one model, so this limits CPU contention rather than memory
    private const int MaxWorkerCount = 4;

    public TranscriptionBackgroundWorker(
        ILogger logger,
        ITranscriptionService transcription,
        IParrotScoringService scoring,
        ParrotConfiguration config)
    {
        _logger = logger.ForContext<TranscriptionBackgroundWorker>();
        _transcription = transcription;
        _scoring = scoring;

        _workerCount = Math.Clamp(config.TranscriptionWorkerCount, 1, MaxWorkerCount);

        // Bounded channel to prevent unbounded memory growth
        // Multiple readers since we have a worker pool
        _channel = Channel.CreateBounded<TranscriptionWorkItem>(
            new BoundedChannelOptions(_workerCount * 2)
            {
                FullMode = BoundedChannelFullMode.Wait,
                SingleReader = false,  // Multiple workers will read
                SingleWriter = false
            });

        // Dedicated jury channel - unbounded since jury comms are never skipped
        _juryChannel = Channel.CreateUnbounded<TranscriptionWorkItem>(
            new UnboundedChannelOptions
            {
                SingleReader = false,
                SingleWriter = false
            });

        _logger.Information(
            "TranscriptionBackgroundWorker created with {WorkerCount} workers + {JuryWorkers} dedicated jury workers",
            _workerCount,
            JuryWorkerCount);
    }

    /// <summary>
    /// Gets the number of pending items in the queue.
    /// </summary>
    public int PendingCount => _channel.Reader.Count;

    /// <summary>
    /// Gets the number of workers in the pool.
    /// </summary>
    public int WorkerCount => _workerCount;

    /// <summary>
    /// Gets whether the transcription service is ready.
    /// </summary>
    public bool IsReady => _transcription.IsReady && _isInitialized;

    /// <summary>
    /// Gets the number of workers currently processing transcription items.
    /// </summary>
    public int ActiveWorkerCount => Volatile.Read(ref _activeWorkerCount);

    /// <summary>
    /// Gets whether all workers are currently busy processing items.
    /// </summary>
    public bool AllWorkersBusy => !_isInitialized || ActiveWorkerCount >= _workerCount;

    /// <summary>
    /// Initializes the underlying transcription service and starts worker tasks.
    /// </summary>
    public async Task InitializeAsync(string modelPath, CancellationToken cancellationToken = default)
    {
        if (_isInitialized)
            return;

        await _transcription.InitializeAsync(modelPath, cancellationToken);

        for (int i = 0; i < _workerCount; i++)
        {
            var workerId = i;
            _workerTasks.Add(Task.Run(() => ProcessQueueAsync(workerId, _channel)));
        }

        for (int i = 0; i < JuryWorkerCount; i++)
        {
            var workerId = _workerCount + i; // Continue worker ID sequence
            _juryWorkerTasks.Add(Task.Run(() => ProcessQueueAsync(workerId, _juryChannel, isJuryWorker: true)));
        }

        _isInitialized = true;
        _logger.Information(
            "TranscriptionBackgroundWorker initialized with {Workers} workers + {JuryWorkers} jury workers",
            _workerCount, JuryWorkerCount);
    }

    /// <summary>
    /// Enqueues a work item for background processing.
    /// </summary>
    public async ValueTask EnqueueAsync(TranscriptionWorkItem item, CancellationToken cancellationToken = default)
    {
        await _channel.Writer.WriteAsync(item, cancellationToken);
        _logger.Debug(
            "Enqueued transcription work item for window {WindowId}, queue depth: {Depth}",
            item.Window.Id,
            PendingCount);
    }

    /// <summary>
    /// Attempts to enqueue a work item, returning false if all workers are busy.
    /// This prevents unbounded queue growth when workers cannot keep up.
    /// </summary>
    /// <param name="item">The work item to enqueue.</param>
    /// <returns>True if enqueued, false if dropped due to capacity.</returns>
    public bool TryEnqueue(TranscriptionWorkItem item)
    {
        if (AllWorkersBusy)
        {
            _logger.Warning(
                "Dropping work item for window {WindowId}: all {Count} workers busy",
                item.Window.Id,
                _workerCount);
            return false;
        }

        if (_channel.Writer.TryWrite(item))
        {
            _logger.Debug(
                "Enqueued work item for window {WindowId}, active: {Active}/{Total}",
                item.Window.Id,
                ActiveWorkerCount,
                _workerCount);
            return true;
        }

        _logger.Warning(
            "Dropping work item for window {WindowId}: queue full",
            item.Window.Id);
        return false;
    }

    /// <summary>
    /// Enqueues a jury radio work item to dedicated jury workers.
    /// This method always succeeds - jury comms are never skipped.
    /// </summary>
    /// <param name="item">The work item to enqueue.</param>
    public void EnqueueJury(TranscriptionWorkItem item)
    {
        if (!_juryChannel.Writer.TryWrite(item))
        {
            // This should never happen with unbounded channel, but log if it does
            _logger.Error(
                "Failed to enqueue jury work item for window {WindowId} - this should not happen",
                item.Window.Id);
            return;
        }

        _logger.Information(
            "Enqueued JURY work item for window {WindowId}, active jury workers: {Active}/{Total}",
            item.Window.Id,
            Volatile.Read(ref _activeJuryWorkerCount),
            JuryWorkerCount);
    }

    private async Task ProcessQueueAsync(
        int workerId,
        Channel<TranscriptionWorkItem> channel,
        bool isJuryWorker = false)
    {
        var workerType = isJuryWorker ? "Jury worker" : "Worker";
        _logger.Debug("{WorkerType} {WorkerId} processing loop started", workerType, workerId);

        try
        {
            await foreach (var item in channel.Reader.ReadAllAsync(_cts.Token))
            {
                await ProcessItemAsync(workerId, item, isJuryWorker);
            }
        }
        catch (OperationCanceledException) when (_cts.IsCancellationRequested)
        {
            _logger.Debug("{WorkerType} {WorkerId} stopping due to cancellation", workerType, workerId);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "{WorkerType} {WorkerId} crashed unexpectedly", workerType, workerId);
        }

        _logger.Debug("{WorkerType} {WorkerId} processing loop stopped", workerType, workerId);
    }

    private async Task ProcessItemAsync(int workerId, TranscriptionWorkItem item, bool isJuryWorker = false)
    {
        // Track active worker count (jury or regular)
        if (isJuryWorker)
            Interlocked.Increment(ref _activeJuryWorkerCount);
        else
            Interlocked.Increment(ref _activeWorkerCount);

        try
        {
            var window = item.Window;
            var workerType = isJuryWorker ? "Jury worker" : "Worker";
            var activeCount = isJuryWorker ? Volatile.Read(ref _activeJuryWorkerCount) : ActiveWorkerCount;
            var totalCount = isJuryWorker ? JuryWorkerCount : _workerCount;

            _logger.Information(
                "{WorkerType} {WorkerId} processing transcription for window {WindowId}, {SampleCount} samples (active: {Active}/{Total})",
                workerType,
                workerId,
                window.Id,
                item.AudioSamples.Length,
                activeCount,
                totalCount);

            // Notify that transcription is starting and record timestamp
            window.TranscriptionStartTime = DateTime.UtcNow;
            TranscriptionStarted?.Invoke(this, new TranscriptionStartedEventArgs { Window = window });

            try
            {
                var transcriptionResult = await _transcription.TranscribeAsync(item.AudioSamples, _cts.Token);
                _logger.Debug(
                    "{WorkerType} {WorkerId} transcription result: '{Text}' ({Duration}ms)",
                    workerType,
                    workerId,
                    transcriptionResult.Text,
                    transcriptionResult.ProcessingTime.TotalMilliseconds);

                // Pass PTT state from work item to transcription result
                transcriptionResult = transcriptionResult with { PttHeld = item.PttHeld };

                // Score
                var score = _scoring.Score(
                    transcriptionResult,
                    window.ExpectedCall,
                    window.WindowDuration);

                // Record transcription end time for timing diagnostics
                window.TranscriptionEndTime = DateTime.UtcNow;

                // Raise completed event
                TranscriptionCompleted?.Invoke(this, new TranscriptionCompletedEventArgs
                {
                    Window = window,
                    Score = score
                });
            }
            catch (OperationCanceledException) when (_cts.IsCancellationRequested)
            {
                _logger.Debug("{WorkerType} {WorkerId} transcription cancelled for window {WindowId}",
                    workerType, workerId, window.Id);
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "{WorkerType} {WorkerId} error processing window {WindowId}",
                    workerType, workerId, window.Id);
                TranscriptionError?.Invoke(this, new TranscriptionErrorEventArgs
                {
                    Window = window,
                    Exception = ex,
                    Message = ex.Message
                });
            }
        }
        finally
        {
            // Decrement the correct counter
            if (isJuryWorker)
                Interlocked.Decrement(ref _activeJuryWorkerCount);
            else
                Interlocked.Decrement(ref _activeWorkerCount);
        }
    }

    public void Dispose()
    {
        if (_isDisposed)
            return;

        _isDisposed = true;
        _logger.Information("TranscriptionBackgroundWorker disposing ({WorkerCount} workers + {JuryWorkers} jury workers)",
            _workerCount, JuryWorkerCount);

        _cts.Cancel();
        _channel.Writer.Complete();
        _juryChannel.Writer.Complete();

        // Wait for all workers to complete with timeout
        var allWorkerTasks = _workerTasks.Concat(_juryWorkerTasks).ToList();
        if (allWorkerTasks.Count > 0)
        {
            var allTasks = Task.WhenAll(allWorkerTasks);
            if (!allTasks.Wait(TimeSpan.FromSeconds(5)))
            {
                _logger.Warning("TranscriptionBackgroundWorker workers did not stop within timeout");
            }
        }

        _cts.Dispose();
        _logger.Information("TranscriptionBackgroundWorker disposed");
    }
}

/// <summary>
/// Event args for transcription started.
/// </summary>
public class TranscriptionStartedEventArgs : EventArgs
{
    public required ParrotWindow Window { get; init; }
}

/// <summary>
/// Event args for transcription completed.
/// </summary>
public class TranscriptionCompletedEventArgs : EventArgs
{
    public required ParrotWindow Window { get; init; }
    public required ParrotScore Score { get; init; }
}

/// <summary>
/// Event args for transcription error.
/// </summary>
public class TranscriptionErrorEventArgs : EventArgs
{
    public required ParrotWindow Window { get; init; }
    public required Exception Exception { get; init; }
    public required string Message { get; init; }
}
