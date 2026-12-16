using System.Diagnostics;
using System.Runtime.Versioning;
using NAudio.Wave;
using Simmer.Core.Parrot.Types;
using Simmer.Core.Simulation;

namespace Simmer.Core.Speech;

[SupportedOSPlatform("windows")]
public class RaceSpeechService : IRaceSpeechService, IDisposable
{
    private readonly KokoroSynthesizer _synthesizer;
    private readonly object _playLock = new();
    private volatile WaveOutEvent? _playing;
    private CancellationTokenSource? _preparing;
    private string? _starterVoiceName;
    private string? _finishControllerVoiceName;
    private string? _juryVoiceName;

    public event EventHandler<PromptLifecycleEventArgs>? PromptStarted;
    public event EventHandler<PromptLifecycleEventArgs>? PromptEnded;

    public string? StarterVoiceName => _starterVoiceName;
    public string? FinishControllerVoiceName => _finishControllerVoiceName;
    public string? JuryVoiceName => _juryVoiceName;

    public RaceSpeechService(KokoroSynthesizer synthesizer)
    {
        _synthesizer = synthesizer;
    }

    public void SetStarterVoice(string? voiceName)
    {
        _starterVoiceName = voiceName;
    }

    public void SetFinishControllerVoice(string? voiceName)
    {
        _finishControllerVoiceName = voiceName;
    }

    public void SetJuryVoice(string? voiceName)
    {
        _juryVoiceName = voiceName;
    }

    public void Speak(string text, VoiceProfile profile)
    {
        Play(Synthesize(text, profile));
    }

    public async Task SpeakAsync(string text, VoiceProfile profile)
    {
        await Task.Run(() => Speak(text, profile));
    }

    /// <inheritdoc />
    public void PrepareRace(IReadOnlyList<Bib> startOrder)
    {
        _preparing?.Cancel();
        var cts = _preparing = new CancellationTokenSource();
        var starter = GetStarterProfile();
        var finish = GetFinishControllerProfile();

        // In the order they are needed, since the race starts while this is still running.
        var calls = new List<(string Text, VoiceProfile Profile)> { (GoText, starter with { Rate = GoRate }) };
        for (var i = 0; i < startOrder.Count; i++)
        {
            calls.Add((i + 1 < startOrder.Count ? StarterCallText(startOrder[i], startOrder[i + 1]) : StarterOnText(startOrder[i]), starter));
            calls.Add((SightText(startOrder[i]), finish));
            calls.Add((FinishText(startOrder[i]), finish));
        }

        _ = Task.Run(() =>
        {
            foreach (var (text, profile) in calls)
            {
                if (cts.IsCancellationRequested) return;
                Synthesize(text, profile);
            }
        }, cts.Token);
    }

    private const string GoText = "GO!";
    private const int GoRate = 2;
    private static string StarterCallText(Bib on, Bib @in) => $"{on.AnnouncementValue} on, {@in.AnnouncementValue} in";
    private static string StarterOnText(Bib bib) => $"{bib.AnnouncementValue} on";
    private static string SightText(Bib bib) => $"sight {bib.AnnouncementValue}";
    private static string FinishText(Bib bib) => $"finish {bib.AnnouncementValue}";

    public void SpeakStarterCall(Bib bibOn, Bib bibIn)
    {
        var text = StarterCallText(bibOn, bibIn);
        var profile = GetStarterProfile();
        Speak(text, profile);
    }

    public async Task SpeakStarterCallAsync(Bib bibOn, Bib bibIn)
    {
        var text = StarterCallText(bibOn, bibIn);
        var expectedPhrase = $"{bibOn.DisplayValue} on, {bibIn.DisplayValue} in";
        var profile = GetStarterProfile();

        await SpeakWithEventsAsync(
            text,
            profile,
            ParrotType.StartCall,
            expectedPhrase,
            bibOn,
            bibIn);
    }

    public async Task SpeakStarterOnAsync(Bib bib)
    {
        var text = StarterOnText(bib);
        var profile = GetStarterProfile();
        await SpeakAsync(text, profile);
    }

    public async Task SpeakStarterInAsync(Bib bib)
    {
        var text = $"{bib.AnnouncementValue} in";
        var profile = GetStarterProfile();
        await SpeakAsync(text, profile);
    }

    public async Task SpeakStarterGoAsync()
    {
        // Sharp, commanding "GO" for Slalom starts - use faster rate for urgency
        var profile = GetStarterProfile() with { Rate = GoRate };
        await SpeakAsync(GoText, profile);
    }

    public void SpeakFinishSight(Bib bib)
    {
        var text = SightText(bib);
        var profile = GetFinishControllerProfile();
        Speak(text, profile);
    }

    public async Task SpeakFinishSightAsync(Bib bib)
    {
        var text = SightText(bib);
        var expectedPhrase = $"sight {bib.DisplayValue}";
        var profile = GetFinishControllerProfile();

        await SpeakWithEventsAsync(
            text,
            profile,
            ParrotType.FinishSight,
            expectedPhrase,
            bib,
            null);
    }

    public void SpeakFinishConfirm(Bib bib)
    {
        var text = FinishText(bib);
        var profile = GetFinishControllerProfile();
        Speak(text, profile);
    }

    public async Task SpeakFinishConfirmAsync(Bib bib)
    {
        var text = FinishText(bib);
        var expectedPhrase = $"finish {bib.DisplayValue}";  // Finish controller says "finish" not "cross"
        var profile = GetFinishControllerProfile();

        await SpeakWithEventsAsync(
            text,
            profile,
            ParrotType.FinishCross,
            expectedPhrase,
            bib,
            null);
    }

    public void Stop()
    {
        _playing?.Stop();
    }

    public IReadOnlyList<string> GetAvailableVoices() => KokoroSynthesizer.Voices;

    private VoiceProfile GetStarterProfile()
    {
        var profile = VoiceProfile.Starter;
        if (!string.IsNullOrEmpty(_starterVoiceName))
        {
            profile = profile with { VoiceName = _starterVoiceName };
        }
        return profile;
    }

    private VoiceProfile GetFinishControllerProfile()
    {
        var profile = VoiceProfile.FinishController;
        if (!string.IsNullOrEmpty(_finishControllerVoiceName))
        {
            profile = profile with { VoiceName = _finishControllerVoiceName };
        }
        return profile;
    }

    private VoiceProfile GetJuryProfile()
    {
        var profile = VoiceProfile.Jury;
        if (!string.IsNullOrEmpty(_juryVoiceName))
        {
            profile = profile with { VoiceName = _juryVoiceName };
        }
        return profile;
    }

    private byte[] Synthesize(string text, VoiceProfile profile)
    {
        // Some calls pass a bare role profile; use the voice chosen for that role.
        var voice = profile.VoiceName ?? profile.Name switch
        {
            nameof(VoiceProfile.Starter) => GetStarterProfile().VoiceName,
            nameof(VoiceProfile.Jury) => GetJuryProfile().VoiceName,
            _ => GetFinishControllerProfile().VoiceName
        };

        // Rate runs from -10 (a third of normal speed) to 10 (three times), as Windows voices did.
        return _synthesizer.GetSpeech(text, voice, MathF.Pow(3, profile.Rate / 10f));
    }

    /// <summary>Plays speech and returns once it has finished. One call plays at a time.</summary>
    private void Play(byte[] pcm)
    {
        lock (_playLock)
        {
            using var finished = new ManualResetEventSlim();
            using var source = new RawSourceWaveStream(pcm, 0, pcm.Length, new WaveFormat(KokoroSynthesizer.SampleRate, 16, 1));
            using var output = new WaveOutEvent { DesiredLatency = 100 };
            output.PlaybackStopped += (_, _) => finished.Set();
            output.Init(source);
            _playing = output;
            output.Play();
            finished.Wait();
            _playing = null;
        }
    }

    private async Task SpeakWithEventsAsync(
        string text,
        VoiceProfile profile,
        ParrotType callType,
        string expectedPhrase,
        Bib primaryBib,
        Bib? secondaryBib)
    {
        // Generate first: listeners take the started event to mean that sound is about to play.
        var speech = await Task.Run(() => Synthesize(text, profile));

        var promptId = Guid.NewGuid();
        var startTicks = DateTime.UtcNow.Ticks;
        var sw = Stopwatch.StartNew();

        // Raise prompt started event
        var startArgs = new PromptLifecycleEventArgs
        {
            PromptId = promptId,
            CallType = callType,
            ExpectedPhrase = expectedPhrase,
            PrimaryBib = primaryBib,
            SecondaryBib = secondaryBib,
            TimestampTicks = startTicks
        };
        PromptStarted?.Invoke(this, startArgs);

        // Speak the text
        await Task.Run(() => Play(speech));

        sw.Stop();
        var endTicks = DateTime.UtcNow.Ticks;

        // Raise prompt ended event
        var endArgs = new PromptLifecycleEventArgs
        {
            PromptId = promptId,
            CallType = callType,
            ExpectedPhrase = expectedPhrase,
            PrimaryBib = primaryBib,
            SecondaryBib = secondaryBib,
            TimestampTicks = endTicks,
            Duration = sw.Elapsed
        };
        PromptEnded?.Invoke(this, endArgs);
    }

    public async Task SpeakWithParrotAsync(string text, VoiceProfile profile, ParrotType callType, Bib primaryBib, string expectedPhrase)
    {
        await SpeakWithEventsAsync(text, profile, callType, expectedPhrase, primaryBib, null);
    }

    public void Dispose()
    {
        _preparing?.Cancel();
        Stop();
        _synthesizer.Dispose();
        GC.SuppressFinalize(this);
    }
}
