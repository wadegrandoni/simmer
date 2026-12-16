using System.Collections.Concurrent;
using SherpaOnnx;

namespace Simmer.Core.Speech;

/// <summary>
/// Text-to-speech using the Kokoro voices, run on the CPU through sherpa-onnx.
/// Results are cached, so a phrase prepared in advance is available immediately.
/// </summary>
public sealed class KokoroSynthesizer : IDisposable
{
    public const int SampleRate = 24000;

    // Name shown to the user, and speaker number in kokoro-en-v0_19.
    // The first three are the defaults for starter, finish controller and jury.
    private static readonly (string Name, int Speaker)[] VoiceTable =
    [
        ("Michael (American)", 6),
        ("Emma (British)", 7),
        ("George (British)", 9),
        ("Adam (American)", 5),
        ("Bella (American)", 1),
        ("Sarah (American)", 3),
        ("Sky (American)", 4),
        ("Isabella (British)", 8),
        ("Lewis (British)", 10)
    ];

    /// <summary>
    /// Silence after every call. The window that listens for the reply reaches back before the end of the
    /// call (ParrotConfiguration.PrePromptBufferSeconds) to catch quick replies. This must be longer than
    /// that, or Simmer hears the end of its own call and can score it as the operator's reply.
    /// </summary>
    internal const int TrailingSilenceMs = 750;

    private readonly string _modelDirectory;
    private readonly Lazy<OfflineTts> _tts;
    private readonly object _generateLock = new();
    private readonly ConcurrentDictionary<(string Text, int Speaker, float Speed), byte[]> _cache = new();
    private bool _isDisposed;

    public KokoroSynthesizer(string modelDirectory)
    {
        _modelDirectory = modelDirectory;
        // PublicationOnly: do not remember a failure, so it works once the model has been downloaded.
        _tts = new Lazy<OfflineTts>(Load, LazyThreadSafetyMode.PublicationOnly);
    }

    public static IReadOnlyList<string> Voices { get; } = VoiceTable.Select(v => v.Name).ToList();

    /// <summary>
    /// Gets 16-bit mono PCM at <see cref="SampleRate"/> for a phrase, generating it if it is not cached.
    /// </summary>
    /// <param name="text">The phrase to speak.</param>
    /// <param name="voiceName">One of <see cref="Voices"/>. Anything else uses the first voice.</param>
    /// <param name="speed">1.0 is normal; higher is faster.</param>
    public byte[] GetSpeech(string text, string? voiceName, float speed)
    {
        var speaker = VoiceTable.FirstOrDefault(v => v.Name == voiceName, VoiceTable[0]).Speaker;
        var key = (text, speaker, speed);
        if (_cache.TryGetValue(key, out var cached)) return cached;

        lock (_generateLock)
        {
            ObjectDisposedException.ThrowIf(_isDisposed, this);
            if (_cache.TryGetValue(key, out cached)) return cached;
            var audio = _tts.Value.Generate(text, speed, speaker);
            return _cache[key] = ToPcm(audio.Samples);
        }
    }

    private OfflineTts Load()
    {
        var config = new OfflineTtsConfig();
        config.Model.Kokoro.Model = Require("model.onnx");
        config.Model.Kokoro.Voices = Require("voices.bin");
        config.Model.Kokoro.Tokens = Require("tokens.txt");
        config.Model.Kokoro.DataDir = Path.GetDirectoryName(Require(Path.Combine("espeak-ng-data", "phontab")))!;
        config.Model.Provider = "cpu";
        config.Model.NumThreads = Math.Clamp(Environment.ProcessorCount / 2, 1, 4);
        return new OfflineTts(config);
    }

    private string Require(string relativePath)
    {
        var path = Path.Combine(_modelDirectory, relativePath);
        // The native library crashes the process rather than throwing if a file is missing.
        return File.Exists(path) ? path
            : throw new FileNotFoundException($"Voice model file not found: {path}. Run build/Get-SpeechModels.ps1.", path);
    }

    /// <summary>
    /// Evens out the level, and makes the silence at each end a fixed length.
    /// </summary>
    internal static byte[] ToPcm(float[] samples)
    {
        var peak = samples.Length == 0 ? 0f : samples.Max(Math.Abs);
        if (peak == 0f) return [];

        var threshold = peak * 0.01f;
        var first = Array.FindIndex(samples, s => Math.Abs(s) > threshold);
        var last = Array.FindLastIndex(samples, s => Math.Abs(s) > threshold);
        first = Math.Max(0, first - SampleRate / 50);                 // keep 20 ms

        var pcm = new byte[(last - first + 1 + SampleRate * TrailingSilenceMs / 1000) * 2];
        var gain = 0.9f / peak * short.MaxValue;
        for (var i = first; i <= last; i++)
        {
            BitConverter.TryWriteBytes(pcm.AsSpan((i - first) * 2), (short)(samples[i] * gain));
        }
        return pcm;
    }

    public void Dispose()
    {
        lock (_generateLock)
        {
            if (_isDisposed) return;
            _isDisposed = true;
            if (_tts.IsValueCreated) _tts.Value.Dispose();
        }
    }
}
