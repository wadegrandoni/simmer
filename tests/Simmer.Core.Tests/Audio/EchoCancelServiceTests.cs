using FluentAssertions;
using Simmer.Core.Audio;

namespace Simmer.Core.Tests.Audio;

public class EchoCancelServiceTests
{
    #region ProcessFrame - No TTS

    [Fact]
    public void ProcessFrame_NoTts_ReturnsFalse()
    {
        var service = new EchoCancelService();
        var frame = CreateTestFrame(DateTime.UtcNow.Ticks);

        var result = service.ProcessFrame(frame);

        result.IsTtsActive.Should().BeFalse();
    }

    #endregion

    #region ProcessFrame - During TTS

    [Fact]
    public void ProcessFrame_DuringTts_ReturnsTrue()
    {
        var service = new EchoCancelService();
        var now = DateTime.UtcNow.Ticks;

        service.NotifyTtsStarted(now);

        var frame = CreateTestFrame(now + TimeSpan.FromMilliseconds(50).Ticks);
        var result = service.ProcessFrame(frame);

        result.IsTtsActive.Should().BeTrue();
    }

    [Fact]
    public void ProcessFrame_TtsStillPlaying_ReturnsTrue()
    {
        var service = new EchoCancelService();
        var now = DateTime.UtcNow.Ticks;

        service.NotifyTtsStarted(now);

        // Frame 500ms after TTS start, TTS still playing
        var frame = CreateTestFrame(now + TimeSpan.FromMilliseconds(500).Ticks);
        var result = service.ProcessFrame(frame);

        result.IsTtsActive.Should().BeTrue();
    }

    #endregion

    #region ProcessFrame - After TTS Ended

    [Fact]
    public void ProcessFrame_WithinPostBuffer_ReturnsTrue()
    {
        var service = new EchoCancelService { PostTtsBufferMs = 100 };
        var now = DateTime.UtcNow.Ticks;

        service.NotifyTtsStarted(now);
        service.NotifyTtsEnded(now + TimeSpan.FromMilliseconds(500).Ticks);

        // Frame 50ms after TTS end (within 100ms buffer)
        var frame = CreateTestFrame(now + TimeSpan.FromMilliseconds(550).Ticks);
        var result = service.ProcessFrame(frame);

        result.IsTtsActive.Should().BeTrue();
    }

    [Fact]
    public void ProcessFrame_AfterPostBuffer_ReturnsFalse()
    {
        var service = new EchoCancelService { PostTtsBufferMs = 100 };
        var now = DateTime.UtcNow.Ticks;

        service.NotifyTtsStarted(now);
        service.NotifyTtsEnded(now + TimeSpan.FromMilliseconds(500).Ticks);

        // Frame 150ms after TTS end (after 100ms buffer)
        var frame = CreateTestFrame(now + TimeSpan.FromMilliseconds(650).Ticks);
        var result = service.ProcessFrame(frame);

        result.IsTtsActive.Should().BeFalse();
    }

    #endregion

    #region ProcessFrame - Before TTS Started

    [Fact]
    public void ProcessFrame_BeforeTtsStarted_ReturnsFalse()
    {
        var service = new EchoCancelService { PreTtsBufferMs = 50 };
        var now = DateTime.UtcNow.Ticks;

        service.NotifyTtsStarted(now);

        // Frame 100ms before TTS start (before pre-buffer of 50ms)
        var frame = CreateTestFrame(now - TimeSpan.FromMilliseconds(100).Ticks);
        var result = service.ProcessFrame(frame);

        result.IsTtsActive.Should().BeFalse();
    }

    [Fact]
    public void ProcessFrame_WithinPreBuffer_ReturnsTrue()
    {
        var service = new EchoCancelService { PreTtsBufferMs = 50 };
        var now = DateTime.UtcNow.Ticks;

        service.NotifyTtsStarted(now);

        // Frame 30ms before TTS start (within 50ms pre-buffer)
        var frame = CreateTestFrame(now - TimeSpan.FromMilliseconds(30).Ticks);
        var result = service.ProcessFrame(frame);

        result.IsTtsActive.Should().BeTrue();
    }

    #endregion

    #region IsTtsActive Property

    [Fact]
    public void IsTtsActive_NoTts_ReturnsFalse()
    {
        var service = new EchoCancelService();

        service.IsTtsActive.Should().BeFalse();
    }

    [Fact]
    public void IsTtsActive_TtsStarted_ReturnsTrue()
    {
        var service = new EchoCancelService();
        service.NotifyTtsStarted(DateTime.UtcNow.Ticks);

        service.IsTtsActive.Should().BeTrue();
    }

    [Fact]
    public void IsTtsActive_TtsEnded_ReturnsFalse()
    {
        var service = new EchoCancelService();
        var now = DateTime.UtcNow.Ticks;

        service.NotifyTtsStarted(now);
        service.NotifyTtsEnded(now + TimeSpan.FromMilliseconds(500).Ticks);

        service.IsTtsActive.Should().BeFalse();
    }

    #endregion

    #region NotifyTtsStarted - New TTS Session

    [Fact]
    public void NotifyTtsStarted_NewSession_ClearsEndTime()
    {
        var service = new EchoCancelService();
        var now = DateTime.UtcNow.Ticks;

        // First TTS session
        service.NotifyTtsStarted(now);
        service.NotifyTtsEnded(now + TimeSpan.FromMilliseconds(500).Ticks);

        // New TTS session starts
        var newStart = now + TimeSpan.FromSeconds(1).Ticks;
        service.NotifyTtsStarted(newStart);

        service.IsTtsActive.Should().BeTrue();

        // Frame during new session should be marked as TTS
        var frame = CreateTestFrame(newStart + TimeSpan.FromMilliseconds(50).Ticks);
        var result = service.ProcessFrame(frame);
        result.IsTtsActive.Should().BeTrue();
    }

    #endregion

    #region Reset

    [Fact]
    public void Reset_ClearsState()
    {
        var service = new EchoCancelService();
        var now = DateTime.UtcNow.Ticks;

        service.NotifyTtsStarted(now);

        service.Reset();

        service.IsTtsActive.Should().BeFalse();

        var frame = CreateTestFrame(now + TimeSpan.FromMilliseconds(50).Ticks);
        var result = service.ProcessFrame(frame);
        result.IsTtsActive.Should().BeFalse();
    }

    #endregion

    #region Buffer Configuration

    [Fact]
    public void PostTtsBufferMs_DefaultValue()
    {
        var service = new EchoCancelService();

        service.PostTtsBufferMs.Should().Be(50);
    }

    [Fact]
    public void PreTtsBufferMs_DefaultValue()
    {
        var service = new EchoCancelService();

        service.PreTtsBufferMs.Should().Be(50);
    }

    [Fact]
    public void PostTtsBufferMs_CanBeChanged()
    {
        var service = new EchoCancelService { PostTtsBufferMs = 200 };
        var now = DateTime.UtcNow.Ticks;

        service.NotifyTtsStarted(now);
        service.NotifyTtsEnded(now + TimeSpan.FromMilliseconds(500).Ticks);

        // Frame 150ms after TTS end (would be outside 100ms default, inside 200ms)
        var frame = CreateTestFrame(now + TimeSpan.FromMilliseconds(650).Ticks);
        var result = service.ProcessFrame(frame);

        result.IsTtsActive.Should().BeTrue();
    }

    [Fact]
    public void ProcessFrame_At50msAfterTtsEnd_IsMarkedAsTts()
    {
        var service = new EchoCancelService(); // Default 50ms post-buffer
        var now = DateTime.UtcNow.Ticks;

        service.NotifyTtsStarted(now);
        service.NotifyTtsEnded(now + TimeSpan.FromMilliseconds(500).Ticks);

        // Frame exactly 50ms after TTS end (at boundary of default 50ms buffer)
        var frame = CreateTestFrame(now + TimeSpan.FromMilliseconds(550).Ticks);
        var result = service.ProcessFrame(frame);

        result.IsTtsActive.Should().BeTrue();
    }

    [Fact]
    public void ProcessFrame_At51msAfterTtsEnd_IsNotMarkedAsTts()
    {
        var service = new EchoCancelService(); // Default 50ms post-buffer
        var now = DateTime.UtcNow.Ticks;

        service.NotifyTtsStarted(now);
        service.NotifyTtsEnded(now + TimeSpan.FromMilliseconds(500).Ticks);

        // Frame 51ms after TTS end (just past 50ms buffer)
        var frame = CreateTestFrame(now + TimeSpan.FromMilliseconds(551).Ticks);
        var result = service.ProcessFrame(frame);

        result.IsTtsActive.Should().BeFalse();
    }

    [Fact]
    public void ProcessFrame_At25msAfterTtsEnd_IsMarkedAsTts()
    {
        var service = new EchoCancelService(); // Default 50ms post-buffer
        var now = DateTime.UtcNow.Ticks;

        service.NotifyTtsStarted(now);
        service.NotifyTtsEnded(now + TimeSpan.FromMilliseconds(500).Ticks);

        // Frame 25ms after TTS end (well within 50ms buffer)
        var frame = CreateTestFrame(now + TimeSpan.FromMilliseconds(525).Ticks);
        var result = service.ProcessFrame(frame);

        result.IsTtsActive.Should().BeTrue();
    }

    #endregion

    #region Thread Safety

    [Fact]
    public void ConcurrentAccess_ThreadSafe()
    {
        var service = new EchoCancelService();
        var startTicks = DateTime.UtcNow.Ticks;
        var cts = new CancellationTokenSource(TimeSpan.FromSeconds(2));

        // TTS state change task
        var stateTask = Task.Run(() =>
        {
            int i = 0;
            while (!cts.Token.IsCancellationRequested)
            {
                var sessionStart = startTicks + i * TimeSpan.FromMilliseconds(100).Ticks;
                service.NotifyTtsStarted(sessionStart);
                Thread.Sleep(10);
                service.NotifyTtsEnded(sessionStart + TimeSpan.FromMilliseconds(50).Ticks);
                i++;
            }
        });

        // Frame processing tasks
        var processTasks = Enumerable.Range(0, 5).Select(_ =>
            Task.Run(() =>
            {
                while (!cts.Token.IsCancellationRequested)
                {
                    var frame = CreateTestFrame(DateTime.UtcNow.Ticks);
                    var result = service.ProcessFrame(frame);
                    var active = service.IsTtsActive;
                }
            })
        );

        Action act = () => Task.WaitAll([stateTask, .. processTasks]);

        act.Should().NotThrow();
    }

    #endregion

    #region Frame Preservation

    [Fact]
    public void ProcessFrame_PreservesOtherProperties()
    {
        var service = new EchoCancelService();
        var originalFrame = new AudioFrame
        {
            Samples = new short[AudioFormat.SamplesPerFrame],
            TimestampTicks = DateTime.UtcNow.Ticks,
            IsTtsActive = false,
            SequenceNumber = 42
        };

        var result = service.ProcessFrame(originalFrame);

        result.SequenceNumber.Should().Be(42);
        result.TimestampTicks.Should().Be(originalFrame.TimestampTicks);
        result.Samples.Length.Should().Be(originalFrame.Samples.Length);
    }

    #endregion

    #region Helper Methods

    private static AudioFrame CreateTestFrame(long timestampTicks)
    {
        return new AudioFrame
        {
            Samples = new short[AudioFormat.SamplesPerFrame],
            TimestampTicks = timestampTicks,
            IsTtsActive = false,
            SequenceNumber = 0
        };
    }

    #endregion
}
