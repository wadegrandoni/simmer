using NAudio.CoreAudioApi;
using NAudio.MediaFoundation;
using NAudio.Wave;
using Serilog;

namespace Simmer.Core.Audio;

/// <summary>
/// Captures audio from a microphone using WASAPI.
/// Delivers 10ms frames at 16kHz mono.
/// </summary>
public class AudioCaptureService : IAudioCaptureService
{
    private readonly ILogger _logger;
    private readonly object _lock = new();

    // Stopping a capture waits for its recording thread, and that thread runs our handlers. So never stop or
    // dispose one while holding _lock: detach it inside the lock, then release it outside.
    private WasapiCapture? _capture;
    private BufferedWaveProvider? _bufferedProvider;
    private WaveFormat? _captureFormat;
    private string? _selectedDeviceId;
    private bool _isCapturing;
    private bool _isDisposed;
    private long _sequenceNumber;
    private volatile float _currentLevel;

    // Buffer for resampling/conversion
    private readonly float[] _resampleBuffer = new float[AudioFormat.SamplesPerFrame * 4]; // Extra room for higher sample rates
    private readonly short[] _outputBuffer = new short[AudioFormat.SamplesPerFrame];
    private readonly byte[] _readBuffer;

    public AudioCaptureService(ILogger logger)
    {
        _logger = logger.ForContext<AudioCaptureService>();
        // Enough bytes for one frame at 48kHz stereo float (worst case)
        _readBuffer = new byte[48000 / 100 * 2 * 4]; // 10ms at 48kHz stereo float
    }

    public event EventHandler<AudioFrameCapturedEventArgs>? FrameCaptured;
    public event EventHandler<AudioCaptureErrorEventArgs>? CaptureError;

    public bool IsCapturing
    {
        get
        {
            lock (_lock)
            {
                return _isCapturing;
            }
        }
    }

    public string? SelectedDeviceId
    {
        get
        {
            lock (_lock)
            {
                return _selectedDeviceId;
            }
        }
    }

    public float CurrentLevel => _currentLevel;

    public IReadOnlyList<AudioDeviceInfo> GetAvailableDevices()
    {
        var devices = new List<AudioDeviceInfo>();

        try
        {
            using var enumerator = new MMDeviceEnumerator();

            // Get default device
            try
            {
                using var defaultDevice = enumerator.GetDefaultAudioEndpoint(DataFlow.Capture, Role.Communications);
                var defaultId = defaultDevice.ID;

                // Get all capture devices
                var collection = enumerator.EnumerateAudioEndPoints(DataFlow.Capture, DeviceState.Active);
                foreach (var device in collection)
                {
                    try
                    {
                        devices.Add(new AudioDeviceInfo
                        {
                            DeviceId = device.ID,
                            Name = device.FriendlyName,
                            IsDefault = device.ID == defaultId
                        });
                    }
                    finally
                    {
                        device.Dispose();
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.Warning(ex, "Could not get default audio device");
            }
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to enumerate audio devices");
        }

        return devices;
    }

    public void SelectDevice(string? deviceId)
    {
        lock (_lock)
        {
            if (_isCapturing)
                throw new InvalidOperationException("Cannot change device while capturing");

            _selectedDeviceId = deviceId;
        }
    }

    public void StartCapture()
    {
        WasapiCapture? failed = null;
        lock (_lock)
        {
            if (_isCapturing)
                return;

            if (_isDisposed)
                throw new ObjectDisposedException(nameof(AudioCaptureService));

            try
            {
                var device = GetCaptureDevice();
                if (device == null)
                {
                    RaiseCaptureError("No audio capture device available");
                    return;
                }

                // Use shared mode for better compatibility
                _capture = new WasapiCapture(device, true, AudioFormat.FrameDurationMs);
                _captureFormat = _capture.WaveFormat;

                _logger.Information(
                    "Starting audio capture: {SampleRate}Hz, {Channels}ch, {BitsPerSample}bit, {Encoding}",
                    _captureFormat.SampleRate,
                    _captureFormat.Channels,
                    _captureFormat.BitsPerSample,
                    _captureFormat.Encoding);

                // Create buffered provider to accumulate samples
                _bufferedProvider = new BufferedWaveProvider(_captureFormat)
                {
                    DiscardOnBufferOverflow = true,
                    BufferDuration = TimeSpan.FromSeconds(1)
                };

                _capture.DataAvailable += OnDataAvailable;
                _capture.RecordingStopped += OnRecordingStopped;

                _sequenceNumber = 0;
                _capture.StartRecording();
                _isCapturing = true;

                _logger.Information("Audio capture started on device: {Device}", device.FriendlyName);
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Failed to start audio capture");
                failed = DetachCapture();
                RaiseCaptureError("Failed to start audio capture", ex);
            }
        }
        Release(failed);
    }

    public void StopCapture()
    {
        WasapiCapture? capture;
        lock (_lock)
        {
            if (!_isCapturing)
                return;

            _isCapturing = false;
            capture = DetachCapture();
        }

        Release(capture);
        _logger.Information("Audio capture stopped");
    }

    public void Dispose()
    {
        lock (_lock)
        {
            if (_isDisposed)
                return;

            _isDisposed = true;
        }

        StopCapture();
    }

    private MMDevice? GetCaptureDevice()
    {
        try
        {
            using var enumerator = new MMDeviceEnumerator();

            if (_selectedDeviceId != null)
            {
                try
                {
                    return enumerator.GetDevice(_selectedDeviceId);
                }
                catch (Exception ex)
                {
                    _logger.Warning(ex, "Selected device not available, falling back to default");
                }
            }

            return enumerator.GetDefaultAudioEndpoint(DataFlow.Capture, Role.Communications);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to get capture device");
            return null;
        }
    }

    private void OnDataAvailable(object? sender, WaveInEventArgs e)
    {
        // Ignore the last moments of a capture that has already been replaced.
        if (!ReferenceEquals(sender, _capture))
            return;

        if (e.BytesRecorded == 0 || _captureFormat == null || _bufferedProvider == null)
            return;

        try
        {
            // Add data to buffer
            _bufferedProvider.AddSamples(e.Buffer, 0, e.BytesRecorded);

            // Calculate how many bytes we need for one output frame
            var bytesPerInputFrame = CalculateBytesPerInputFrame();
            if (bytesPerInputFrame <= 0)
                return;

            // Process complete frames
            while (_bufferedProvider.BufferedBytes >= bytesPerInputFrame)
            {
                var bytesRead = _bufferedProvider.Read(_readBuffer, 0, bytesPerInputFrame);
                if (bytesRead < bytesPerInputFrame)
                    break;

                ProcessFrame(_readBuffer, bytesRead);
            }
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error processing audio data");
        }
    }

    private int CalculateBytesPerInputFrame()
    {
        if (_captureFormat == null)
            return 0;

        // Calculate samples needed at capture rate to produce one output frame
        var inputSamplesNeeded = (int)Math.Ceiling(
            AudioFormat.SamplesPerFrame * (_captureFormat.SampleRate / (double)AudioFormat.SampleRate));

        return inputSamplesNeeded * _captureFormat.Channels * (_captureFormat.BitsPerSample / 8);
    }

    private void ProcessFrame(byte[] buffer, int bytesRead)
    {
        if (_captureFormat == null)
            return;

        var timestampTicks = DateTime.UtcNow.Ticks;

        // Convert to mono float samples
        var floatSamples = ConvertToMonoFloat(buffer, bytesRead);
        if (floatSamples == null || floatSamples.Length == 0)
            return;

        // Calculate level before resampling
        _currentLevel = CalculateLevel(floatSamples);

        // Resample to 16kHz if needed
        var resampledSamples = Resample(floatSamples);

        // Convert to 16-bit PCM
        var outputSamples = ConvertToInt16(resampledSamples);

        // Create frame
        var frame = new AudioFrame
        {
            Samples = outputSamples,
            TimestampTicks = timestampTicks,
            IsTtsActive = false, // Will be set by EchoCancelService
            SequenceNumber = Interlocked.Increment(ref _sequenceNumber)
        };

        // Raise event
        FrameCaptured?.Invoke(this, new AudioFrameCapturedEventArgs { Frame = frame });
    }

    private float[]? ConvertToMonoFloat(byte[] buffer, int bytesRead)
    {
        if (_captureFormat == null)
            return null;

        var channels = _captureFormat.Channels;
        var bytesPerSample = _captureFormat.BitsPerSample / 8;
        var totalSamples = bytesRead / bytesPerSample;
        var samplesPerChannel = totalSamples / channels;

        if (samplesPerChannel == 0)
            return null;

        var result = new float[samplesPerChannel];

        if (_captureFormat.Encoding == WaveFormatEncoding.IeeeFloat)
        {
            // Float format
            for (int i = 0; i < samplesPerChannel; i++)
            {
                float sum = 0;
                for (int ch = 0; ch < channels; ch++)
                {
                    var offset = (i * channels + ch) * bytesPerSample;
                    sum += BitConverter.ToSingle(buffer, offset);
                }
                result[i] = sum / channels;
            }
        }
        else if (_captureFormat.Encoding == WaveFormatEncoding.Pcm)
        {
            // PCM format
            if (bytesPerSample == 2)
            {
                // 16-bit PCM
                for (int i = 0; i < samplesPerChannel; i++)
                {
                    float sum = 0;
                    for (int ch = 0; ch < channels; ch++)
                    {
                        var offset = (i * channels + ch) * bytesPerSample;
                        sum += BitConverter.ToInt16(buffer, offset) / 32768f;
                    }
                    result[i] = sum / channels;
                }
            }
            else if (bytesPerSample == 4)
            {
                // 32-bit PCM
                for (int i = 0; i < samplesPerChannel; i++)
                {
                    float sum = 0;
                    for (int ch = 0; ch < channels; ch++)
                    {
                        var offset = (i * channels + ch) * bytesPerSample;
                        sum += BitConverter.ToInt32(buffer, offset) / 2147483648f;
                    }
                    result[i] = sum / channels;
                }
            }
        }
        else if (_captureFormat.Encoding == WaveFormatEncoding.Extensible)
        {
            // WaveFormatExtensible - check subformat
            if (_captureFormat is WaveFormatExtensible wfe)
            {
                if (wfe.SubFormat == AudioSubtypes.MFAudioFormat_Float)
                {
                    // Float format
                    for (int i = 0; i < samplesPerChannel; i++)
                    {
                        float sum = 0;
                        for (int ch = 0; ch < channels; ch++)
                        {
                            var offset = (i * channels + ch) * bytesPerSample;
                            sum += BitConverter.ToSingle(buffer, offset);
                        }
                        result[i] = sum / channels;
                    }
                }
                else
                {
                    // Assume PCM
                    for (int i = 0; i < samplesPerChannel; i++)
                    {
                        float sum = 0;
                        for (int ch = 0; ch < channels; ch++)
                        {
                            var offset = (i * channels + ch) * bytesPerSample;
                            if (bytesPerSample == 2)
                                sum += BitConverter.ToInt16(buffer, offset) / 32768f;
                            else if (bytesPerSample == 4)
                                sum += BitConverter.ToInt32(buffer, offset) / 2147483648f;
                        }
                        result[i] = sum / channels;
                    }
                }
            }
        }

        return result;
    }

    private float[] Resample(float[] input)
    {
        if (_captureFormat == null || _captureFormat.SampleRate == AudioFormat.SampleRate)
            return input;

        // Simple linear interpolation resampling
        var ratio = (double)_captureFormat.SampleRate / AudioFormat.SampleRate;
        var outputLength = AudioFormat.SamplesPerFrame;
        var output = new float[outputLength];

        for (int i = 0; i < outputLength; i++)
        {
            var srcIndex = i * ratio;
            var srcIndexInt = (int)srcIndex;
            var frac = (float)(srcIndex - srcIndexInt);

            if (srcIndexInt >= input.Length - 1)
            {
                output[i] = input[input.Length - 1];
            }
            else
            {
                output[i] = input[srcIndexInt] * (1 - frac) + input[srcIndexInt + 1] * frac;
            }
        }

        return output;
    }

    private short[] ConvertToInt16(float[] input)
    {
        var output = new short[AudioFormat.SamplesPerFrame];
        var length = Math.Min(input.Length, output.Length);

        for (int i = 0; i < length; i++)
        {
            // Clamp and convert
            var sample = Math.Clamp(input[i], -1f, 1f);
            output[i] = (short)(sample * 32767);
        }

        return output;
    }

    private static float CalculateLevel(float[] samples)
    {
        if (samples.Length == 0)
            return 0;

        // RMS level
        var sum = 0.0;
        foreach (var sample in samples)
        {
            sum += sample * sample;
        }
        var rms = (float)Math.Sqrt(sum / samples.Length);

        // Convert to 0-1 range (RMS of full scale sine is ~0.707)
        return Math.Min(rms / 0.707f, 1f);
    }

    private void OnRecordingStopped(object? sender, StoppedEventArgs e)
    {
        if (e.Exception != null)
        {
            _logger.Error(e.Exception, "Recording stopped with error");
            RaiseCaptureError("Recording stopped unexpectedly", e.Exception);
        }

        lock (_lock)
        {
            if (ReferenceEquals(sender, _capture))
                _isCapturing = false;
        }
    }

    /// <summary>Forgets the current capture and returns it. Call while holding the lock.</summary>
    private WasapiCapture? DetachCapture()
    {
        var capture = _capture;
        if (capture != null)
        {
            capture.DataAvailable -= OnDataAvailable;
            capture.RecordingStopped -= OnRecordingStopped;
        }

        // Keep the format and buffer: the recording thread may still be finishing a frame with them.
        // StartCapture replaces both.
        _capture = null;
        return capture;
    }

    /// <summary>Stops a detached capture and waits for its thread. Never call while holding the lock.</summary>
    private void Release(WasapiCapture? capture)
    {
        if (capture == null) return;

        try
        {
            capture.StopRecording();
        }
        catch (Exception ex)
        {
            _logger.Warning(ex, "Error stopping recording");
        }
        capture.Dispose();
    }

    private void RaiseCaptureError(string message, Exception? exception = null)
    {
        CaptureError?.Invoke(this, new AudioCaptureErrorEventArgs
        {
            Message = message,
            Exception = exception
        });
    }
}
