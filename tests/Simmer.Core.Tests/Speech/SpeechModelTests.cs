using System.Diagnostics;
using FluentAssertions;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;
using Simmer.Core.Parrot.Services;
using Simmer.Core.Simulation;
using Simmer.Core.Speech;
using Simmer.Core.Tests.Helpers;
using Xunit.Abstractions;

namespace Simmer.Core.Tests.Speech;

/// <summary>Runs only when the speech models have been downloaded (build/Get-SpeechModels.ps1).</summary>
public sealed class SpeechModelFactAttribute : FactAttribute
{
    public static readonly string ModelsDirectory = FindModels();

    public SpeechModelFactAttribute()
    {
        if (!Directory.Exists(SpeechModelFixture.Parakeet) || !Directory.Exists(SpeechModelFixture.Kokoro))
            Skip = "Speech models not downloaded. Run build/Get-SpeechModels.ps1.";
    }

    private static string FindModels()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "Simmer.slnx"))) dir = dir.Parent;
        return Path.Combine(dir?.FullName ?? "", "src", "Simmer.UI.Wpf", "Models");
    }
}

public sealed class SpeechModelFixture : IAsyncLifetime
{
    public static string Parakeet => Path.Combine(SpeechModelFactAttribute.ModelsDirectory, "sherpa-onnx-nemo-parakeet-tdt-0.6b-v2-int8");
    public static string Kokoro => Path.Combine(SpeechModelFactAttribute.ModelsDirectory, "kokoro-en-v0_19");

    public ParakeetTranscriptionService Recognizer { get; } = new(TestLogger.CreateNull());
    public KokoroSynthesizer Voice { get; } = new(Kokoro);

    public async Task InitializeAsync()
    {
        if (Directory.Exists(Parakeet)) await Recognizer.InitializeAsync(Parakeet);
    }

    public Task DisposeAsync()
    {
        Recognizer.Dispose();
        Voice.Dispose();
        return Task.CompletedTask;
    }

    /// <summary>Generates a phrase in the format the microphone delivers: 16 kHz, with silence around it.</summary>
    public short[] Say(string text, string voice, float speed = 1f)
    {
        var pcm = Voice.GetSpeech(text, voice, speed);
        var source = new RawSourceWaveStream(pcm, 0, pcm.Length, new WaveFormat(KokoroSynthesizer.SampleRate, 16, 1));
        var resampled = new WdlResamplingSampleProvider(source.ToSampleProvider(), 16000);
        var samples = new List<short>(new short[4800]);
        var buffer = new float[4096];
        for (int n; (n = resampled.Read(buffer, 0, buffer.Length)) > 0;)
            samples.AddRange(buffer.Take(n).Select(s => (short)(s * 0.5f * short.MaxValue)));
        samples.AddRange(new short[4800]);
        return samples.ToArray();
    }
}

public sealed class SpeechModelTests(SpeechModelFixture models, ITestOutputHelper output) : IClassFixture<SpeechModelFixture>
{
    private readonly ParrotScoringService _scoring = new();

    [SpeechModelFact]
    public async Task RaceCalls_AreUnderstoodInEveryVoice()
    {
        Bib[] bibs = ["FA", "FB", "FC", .. Enumerable.Range(1, 16).Select(i => new Bib(i))];
        int total = 0, correct = 0;
        var slowest = TimeSpan.Zero;

        for (var i = 0; i + 1 < bibs.Length; i++)
        {
            Bib on = bibs[i], next = bibs[i + 1];
            var voice = KokoroSynthesizer.Voices[i % KokoroSynthesizer.Voices.Count];

            foreach (var (text, kind) in new[]
            {
                ($"{on.AnnouncementValue} on, {next.AnnouncementValue} in", 0),
                ($"sight {on.AnnouncementValue}", 1),
                ($"finish {on.AnnouncementValue}", 2)
            })
            {
                var heard = await models.Recognizer.TranscribeAsync(models.Say(text, voice));
                var score = kind switch
                {
                    0 => _scoring.ScoreStartCall(heard.Text, on, next, heard.ProcessingTime, TimeSpan.Zero),
                    1 => _scoring.ScoreSightCall(heard.Text, on, heard.ProcessingTime, TimeSpan.Zero),
                    _ => _scoring.ScoreCrossCall(heard.Text, on, heard.ProcessingTime, TimeSpan.Zero)
                };

                total++;
                if (score.Passed && score.Reason.StartsWith("Correct")) correct++;
                else output.WriteLine($"{voice}: '{text}' heard as '{heard.Text}' - {score.Reason}");
                if (heard.ProcessingTime > slowest) slowest = heard.ProcessingTime;
            }
        }

        output.WriteLine($"{correct}/{total} fully correct; slowest recognition {slowest.TotalMilliseconds:0} ms");
        (correct / (double)total).Should().BeGreaterThan(0.9);
    }

    [SpeechModelFact]
    public async Task OtherPrompts_AreSpokenClearly()
    {
        foreach (var (text, voice, speed, expected) in new[]
        {
            ("GO!", 0, 1.25f, "go"),
            ("last racer", 0, 1.1f, "last racer"),
            ("Bib 1 abandoned course", 2, 0.9f, "abandoned course"),
            ("Bib one eight DNF", 2, 0.9f, "d ?n ?f"),
            ("Racer one two is DNS, Did Not Start", 2, 0.9f, "did not start"),
            ("Hand time for last bib one five, minutes: 41, seconds: 30, hundredths: 80", 1, 1f, "hand time.*hundredths")
        })
        {
            var heard = await models.Recognizer.TranscribeAsync(models.Say(text, KokoroSynthesizer.Voices[voice], speed));
            output.WriteLine($"'{text}' heard as '{heard.Text}'");
            heard.Text.ToLowerInvariant().Should().MatchRegex(expected);
        }
    }

    [SpeechModelFact]
    public async Task Transcribe_ManyAtOnce_GivesTheSameTextAsOneAtATime()
    {
        var clips = Enumerable.Range(10, 8).Select(i => models.Say($"finish {new Bib(i).AnnouncementValue}", KokoroSynthesizer.Voices[0])).ToList();
        var expected = new List<string>();
        foreach (var clip in clips) expected.Add((await models.Recognizer.TranscribeAsync(clip)).Text);

        var together = await Task.WhenAll(clips.Concat(clips).Concat(clips).Select(c => models.Recognizer.TranscribeAsync(c)));

        together.Select(r => r.Text).Should().Equal(expected.Concat(expected).Concat(expected));
    }

    [SpeechModelFact]
    public async Task Transcribe_SilenceAndVeryShortClips_GiveNoText()
    {
        (await models.Recognizer.TranscribeAsync(new short[40000])).Text.Should().BeEmpty();
        (await models.Recognizer.TranscribeAsync(new short[800])).Text.Should().BeEmpty();
        (await models.Recognizer.TranscribeAsync([])).Text.Should().BeEmpty();
    }

    /// <summary>
    /// Compares lengths, because the recognizer writes "F three" and "E F F three" the same way.
    /// </summary>
    [SpeechModelFact]
    public void Forerunners_AreSaidAsOneLetter_NotSpelledOut()
    {
        foreach (var voice in KokoroSynthesizer.Voices.Take(3))
        {
            var actual = models.Voice.GetSpeech($"{new Bib("FC").AnnouncementValue} on", voice, 1f).Length;
            var spelledOut = models.Voice.GetSpeech("E F F three on", voice, 1f).Length;
            (spelledOut - actual).Should().BeGreaterThan(KokoroSynthesizer.SampleRate * 2 / 5, "spelling it out takes at least 0.2 s longer");
        }
    }

    [SpeechModelFact]
    public void GetSpeech_SecondTime_IsImmediate()
    {
        var first = models.Voice.GetSpeech("sight nine nine", KokoroSynthesizer.Voices[1], 1f);
        var sw = Stopwatch.StartNew();
        models.Voice.GetSpeech("sight nine nine", KokoroSynthesizer.Voices[1], 1f).Should().BeSameAs(first);
        sw.ElapsedMilliseconds.Should().BeLessThan(20);
    }

    [Fact]
    public void GetSpeech_ModelMissing_SaysHowToGetIt()
    {
        using var synthesizer = new KokoroSynthesizer("no-such-folder");
        var act = () => synthesizer.GetSpeech("go", null, 1f);
        act.Should().Throw<FileNotFoundException>().WithMessage("*Get-SpeechModels*");
    }

    [Fact]
    public async Task Recognizer_ModelMissing_SaysHowToGetIt()
    {
        using var service = new ParakeetTranscriptionService(TestLogger.CreateNull());
        var act = () => service.InitializeAsync("no-such-folder");
        await act.Should().ThrowAsync<FileNotFoundException>().WithMessage("*Get-SpeechModels*");
        service.IsReady.Should().BeFalse();
    }

    [Fact]
    public void TrailingSilence_OutlastsTheListeningWindowPreBuffer()
    {
        KokoroSynthesizer.TrailingSilenceMs.Should().BeGreaterThan(
            (int)(new Simmer.Core.Parrot.Configuration.ParrotConfiguration().PrePromptBufferSeconds * 1000) + 100);
    }

    [Fact]
    public void ToPcm_FixesSilenceAndEvensOutLevel()
    {
        var samples = new float[KokoroSynthesizer.SampleRate * 3];
        for (var i = KokoroSynthesizer.SampleRate; i < KokoroSynthesizer.SampleRate * 2; i++) samples[i] = i % 2 == 0 ? 0.2f : -0.2f;

        var pcm = KokoroSynthesizer.ToPcm(samples);

        TimeSpan.FromSeconds(pcm.Length / 2.0 / KokoroSynthesizer.SampleRate).TotalSeconds.Should().BeApproximately(1.77, 0.001);
        Enumerable.Range(0, pcm.Length / 2).Max(i => Math.Abs((int)BitConverter.ToInt16(pcm, i * 2))).Should().BeInRange(29000, 30000);
    }
}
