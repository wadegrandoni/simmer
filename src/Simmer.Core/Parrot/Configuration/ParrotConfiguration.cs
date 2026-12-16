namespace Simmer.Core.Parrot.Configuration;

/// <summary>
/// Defines how overlapping TTS prompts are handled.
/// </summary>
public enum OverlapHandlingMode
{
    /// <summary>
    /// Skip both calls when overlap is detected. The first call's window is aborted
    /// and the second call is not started. This is the safest option.
    /// </summary>
    SkipBoth,

    /// <summary>
    /// Abort the first call and capture the second. The audio buffer is cleared
    /// and a new window is created for the latest prompt.
    /// </summary>
    PreferLatest
}

/// <summary>
/// Configuration settings for the parrot transcription feature.
/// </summary>
public class ParrotConfiguration
{
    /// <summary>
    /// Folder containing the speech recognition model, relative to the application folder.
    /// </summary>
    public string ModelPath { get; set; } = "Models/sherpa-onnx-nemo-parakeet-tdt-0.6b-v2-int8";

    /// <summary>
    /// Fixed duration in seconds for the listening window after TTS ends.
    /// This is the total time the app listens for the operator's parrot response.
    /// </summary>
    public double ListeningWindowSeconds { get; set; } = 2.5;

    /// <summary>
    /// Number of parallel transcription workers.
    /// Workers share one copy of the model.
    /// Maximum is capped at 4 regardless of CPU count.
    /// </summary>
    public int TranscriptionWorkerCount { get; set; } = 2;

    /// <summary>
    /// Duration in seconds to add after prompt ends for the parrot window.
    /// Allows time for operator to complete their response.
    /// </summary>
    [Obsolete("Use ListeningWindowSeconds instead. This property is kept for backwards compatibility.")]
    public double PostPromptWindowSeconds { get; set; } = 2.0;

    /// <summary>
    /// Duration in seconds of pre-buffer to capture before prompt.
    /// Helps catch operator responses that start slightly early.
    /// </summary>
    public double PrePromptBufferSeconds { get; set; } = 0.5;

    /// <summary>
    /// Whether parrot mode is enabled by default when starting a simulation.
    /// </summary>
    public bool EnabledByDefault { get; set; } = true;

    /// <summary>
    /// Post-TTS buffer in milliseconds for echo cancellation.
    /// Accounts for room reverb after TTS playback ends.
    /// Lower values (50ms) reduce latency but may capture slight TTS echo.
    /// Higher values (100ms+) are safer but may clip the operator's first syllable.
    /// </summary>
    public int PostTtsBufferMs { get; set; } = 50;

    /// <summary>
    /// Pre-TTS buffer in milliseconds for echo cancellation.
    /// Accounts for potential timing misalignment.
    /// </summary>
    public int PreTtsBufferMs { get; set; } = 50;

    /// <summary>
    /// Minimum audio level (0-1) to consider for transcription.
    /// Audio below this threshold may be treated as silence.
    /// </summary>
    public float MinAudioLevel { get; set; } = 0.01f;

    /// <summary>
    /// Maximum duration in seconds for a single transcription window.
    /// Prevents excessively long transcription attempts.
    /// </summary>
    public double MaxWindowDurationSeconds { get; set; } = 10.0;

    /// <summary>
    /// Minimum time in seconds between TTS broadcasts to allow transcription.
    /// If another TTS starts within this window after the previous ended, transcription is skipped.
    /// This prevents corrupted results when TTS calls are too close together.
    /// </summary>
    public double MinTtsSeparationSeconds { get; set; } = 1.0;

    /// <summary>
    /// Enable Voice Activity Detection (VAD) based early window termination.
    /// When enabled, the listening window will close early after detecting
    /// speech followed by silence, reducing latency.
    /// </summary>
    public bool EnableVadEarlyTermination { get; set; } = true;

    /// <summary>
    /// Duration of silence in milliseconds after speech that triggers early window termination.
    /// Only used when EnableVadEarlyTermination is true.
    /// </summary>
    public int VadSilenceThresholdMs { get; set; } = 500;

    /// <summary>
    /// Audio level threshold (0-1) to detect speech.
    /// Values above this threshold are considered speech.
    /// Only used when EnableVadEarlyTermination is true.
    /// </summary>
    public float VadSpeechThreshold { get; set; } = 0.02f;

    /// <summary>
    /// Minimum window duration in milliseconds before early termination is allowed.
    /// Prevents premature termination before operator has chance to speak.
    /// Only used when EnableVadEarlyTermination is true.
    /// </summary>
    public int VadMinWindowMs { get; set; } = 500;

    /// <summary>
    /// How to handle overlapping TTS prompts that occur within MinTtsSeparationSeconds.
    /// SkipBoth: Skip both calls to avoid corrupted audio.
    /// PreferLatest (default): Abort first call and capture second call only.
    /// </summary>
    public OverlapHandlingMode OverlapHandling { get; set; } = OverlapHandlingMode.PreferLatest;
}
