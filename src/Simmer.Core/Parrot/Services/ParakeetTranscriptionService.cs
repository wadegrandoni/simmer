using System.Diagnostics;
using Serilog;
using SherpaOnnx;
using Simmer.Core.Parrot.Types;

namespace Simmer.Core.Parrot.Services;

/// <summary>
/// Speech-to-text using NVIDIA Parakeet TDT, run on the CPU through sherpa-onnx.
/// </summary>
public sealed class ParakeetTranscriptionService : ITranscriptionService
{
    private const int SampleRate = 16000;

    private readonly ILogger _logger;
    private readonly ReaderWriterLockSlim _lifetime = new();
    private OfflineRecognizer? _recognizer;
    private bool _isDisposed;

    public ParakeetTranscriptionService(ILogger logger)
    {
        _logger = logger.ForContext<ParakeetTranscriptionService>();
    }

    /// <inheritdoc />
    public bool IsReady => _recognizer != null && !_isDisposed;

    /// <inheritdoc />
    public async Task InitializeAsync(string modelDirectory, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(modelDirectory);
        ObjectDisposedException.ThrowIf(_isDisposed, this);
        cancellationToken.ThrowIfCancellationRequested();
        if (_recognizer != null) return;

        var config = new OfflineRecognizerConfig();
        config.ModelConfig.Transducer.Encoder = RequireFile(modelDirectory, "encoder.int8.onnx");
        config.ModelConfig.Transducer.Decoder = RequireFile(modelDirectory, "decoder.int8.onnx");
        config.ModelConfig.Transducer.Joiner = RequireFile(modelDirectory, "joiner.int8.onnx");
        config.ModelConfig.Tokens = RequireFile(modelDirectory, "tokens.txt");
        config.ModelConfig.ModelType = "nemo_transducer";
        config.ModelConfig.Provider = "cpu";
        config.ModelConfig.NumThreads = Math.Clamp(Environment.ProcessorCount / 2, 1, 4);

        _logger.Information("Loading Parakeet model from: {ModelDirectory}", modelDirectory);
        var sw = Stopwatch.StartNew();
        _recognizer = await Task.Run(() => new OfflineRecognizer(config), cancellationToken);
        _logger.Information("Parakeet model loaded in {ElapsedMs}ms", sw.ElapsedMilliseconds);
    }

    /// <inheritdoc />
    public Task<TranscriptionResult> TranscribeAsync(short[] samples, CancellationToken cancellationToken = default)
    {
        if (samples.Length == 0) return Task.FromResult(TranscriptionResult.Empty);
        return Task.Run(() => Transcribe(samples), cancellationToken);
    }

    private TranscriptionResult Transcribe(short[] samples)
    {
        // Many transcriptions may share the recognizer, but none may be running while it is freed.
        _lifetime.EnterReadLock();
        try
        {
            ObjectDisposedException.ThrowIf(_isDisposed, this);
            var recognizer = _recognizer
                ?? throw new InvalidOperationException("Service not initialized - call InitializeAsync first");

            var sw = Stopwatch.StartNew();
            using var stream = recognizer.CreateStream();
            // Pad short clips with silence to one second; the model invents words for anything very short.
            var audio = new float[Math.Max(samples.Length, SampleRate)];
            for (var i = 0; i < samples.Length; i++) audio[i] = samples[i] / 32768f;
            stream.AcceptWaveform(SampleRate, audio);
            recognizer.Decode(stream);

            return new TranscriptionResult
            {
                Text = stream.Result.Text.Trim(),
                ProcessingTime = sw.Elapsed,
                Success = true
            };
        }
        finally
        {
            _lifetime.ExitReadLock();
        }
    }

    private static string RequireFile(string directory, string fileName)
    {
        var path = Path.Combine(directory, fileName);
        // The native library crashes the process rather than throwing if a file is missing.
        return File.Exists(path) ? path
            : throw new FileNotFoundException($"Speech recognition model file not found: {path}. Run build/Get-SpeechModels.ps1.", path);
    }

    public void Dispose()
    {
        _lifetime.EnterWriteLock();
        try
        {
            if (_isDisposed) return;
            _isDisposed = true;
            _recognizer?.Dispose();
            _recognizer = null;
        }
        finally
        {
            _lifetime.ExitWriteLock();
        }
    }
}
