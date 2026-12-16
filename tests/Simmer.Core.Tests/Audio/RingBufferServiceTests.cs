using FluentAssertions;
using Simmer.Core.Audio;

namespace Simmer.Core.Tests.Audio;

public class RingBufferServiceTests
{
    #region Write and Basic Properties

    [Fact]
    public void Write_SingleFrame_UpdatesProperties()
    {
        var buffer = new RingBufferService(10); // 10 second buffer for testing
        var frame = CreateTestFrame(DateTime.UtcNow.Ticks);

        buffer.Write(frame);

        buffer.FrameCount.Should().Be(1);
        buffer.FillLevel.Should().BeGreaterThan(0);
        buffer.OldestTimestampTicks.Should().NotBeNull();
        buffer.NewestTimestampTicks.Should().NotBeNull();
    }

    [Fact]
    public void Write_MultipleFrames_TracksCount()
    {
        var buffer = new RingBufferService(10);
        var startTicks = DateTime.UtcNow.Ticks;

        for (int i = 0; i < 100; i++)
        {
            var frame = CreateTestFrame(startTicks + i * TimeSpan.FromMilliseconds(10).Ticks, i);
            buffer.Write(frame);
        }

        buffer.FrameCount.Should().Be(100);
    }

    [Fact]
    public void Write_InvalidFrameSize_ThrowsException()
    {
        var buffer = new RingBufferService(10);
        var badFrame = new AudioFrame
        {
            Samples = new short[100], // Wrong size
            TimestampTicks = DateTime.UtcNow.Ticks,
            IsTtsActive = false,
            SequenceNumber = 0
        };

        Action act = () => buffer.Write(badFrame);

        act.Should().Throw<ArgumentException>();
    }

    #endregion

    #region FillLevel and Overflow

    [Fact]
    public void FillLevel_PartiallyFilled_ReturnsCorrectRatio()
    {
        var buffer = new RingBufferService(1); // 1 second = 100 frames
        var startTicks = DateTime.UtcNow.Ticks;

        // Write 50 frames (half of 1 second buffer)
        for (int i = 0; i < 50; i++)
        {
            buffer.Write(CreateTestFrame(startTicks + i * TimeSpan.FromMilliseconds(10).Ticks, i));
        }

        buffer.FillLevel.Should().BeApproximately(0.5, 0.01);
    }

    [Fact]
    public void Write_ExceedsCapacity_OverwritesOldestFrames()
    {
        var buffer = new RingBufferService(1); // 1 second = 100 frames
        var startTicks = DateTime.UtcNow.Ticks;

        // Write 150 frames (1.5x capacity)
        for (int i = 0; i < 150; i++)
        {
            buffer.Write(CreateTestFrame(startTicks + i * TimeSpan.FromMilliseconds(10).Ticks, i));
        }

        buffer.FrameCount.Should().Be(100); // Max capacity
        buffer.FillLevel.Should().Be(1.0);

        // Oldest should be frame 50 (first 50 were overwritten)
        var oldestTicks = buffer.OldestTimestampTicks!.Value;
        var expectedOldest = startTicks + 50 * TimeSpan.FromMilliseconds(10).Ticks;
        oldestTicks.Should().Be(expectedOldest);
    }

    #endregion

    #region ReadLastSeconds

    [Fact]
    public void ReadLastSeconds_ReturnsCorrectDuration()
    {
        var buffer = new RingBufferService(10);
        var startTicks = DateTime.UtcNow.Ticks;

        // Write 5 seconds of frames (500 frames)
        for (int i = 0; i < 500; i++)
        {
            buffer.Write(CreateTestFrame(startTicks + i * TimeSpan.FromMilliseconds(10).Ticks, i));
        }

        var segment = buffer.ReadLastSeconds(2.0);

        segment.Should().NotBeNull();
        segment!.Value.Duration.TotalSeconds.Should().BeApproximately(2.0, 0.1);
        segment.Value.Samples.Length.Should().Be(200 * AudioFormat.SamplesPerFrame);
    }

    [Fact]
    public void ReadLastSeconds_EmptyBuffer_ReturnsNull()
    {
        var buffer = new RingBufferService(10);

        var segment = buffer.ReadLastSeconds(1.0);

        segment.Should().BeNull();
    }

    [Fact]
    public void ReadLastSeconds_RequestMoreThanAvailable_ReturnsAllAvailable()
    {
        var buffer = new RingBufferService(10);
        var startTicks = DateTime.UtcNow.Ticks;

        // Write 1 second of frames
        for (int i = 0; i < 100; i++)
        {
            buffer.Write(CreateTestFrame(startTicks + i * TimeSpan.FromMilliseconds(10).Ticks, i));
        }

        var segment = buffer.ReadLastSeconds(5.0); // Request 5 seconds, only 1 available

        segment.Should().NotBeNull();
        segment!.Value.Duration.TotalSeconds.Should().BeApproximately(1.0, 0.1);
    }

    #endregion

    #region ReadRange

    [Fact]
    public void ReadRange_ValidRange_ReturnsCorrectSegment()
    {
        var buffer = new RingBufferService(10);
        var startTicks = DateTime.UtcNow.Ticks;

        // Write 5 seconds of frames
        for (int i = 0; i < 500; i++)
        {
            buffer.Write(CreateTestFrame(startTicks + i * TimeSpan.FromMilliseconds(10).Ticks, i));
        }

        var rangeStartTicks = startTicks + TimeSpan.FromSeconds(2).Ticks;
        var rangeEndTicks = startTicks + TimeSpan.FromSeconds(4).Ticks;

        var segment = buffer.ReadRange(rangeStartTicks, rangeEndTicks);

        segment.Should().NotBeNull();
        Math.Abs(segment!.Value.StartTimestampTicks - rangeStartTicks).Should().BeLessThan(TimeSpan.FromMilliseconds(20).Ticks);
        segment.Value.Duration.TotalSeconds.Should().BeApproximately(2.0, 0.2);
    }

    [Fact]
    public void ReadRange_OutsideBuffer_ReturnsNull()
    {
        var buffer = new RingBufferService(10);
        var startTicks = DateTime.UtcNow.Ticks;

        // Write 1 second of frames
        for (int i = 0; i < 100; i++)
        {
            buffer.Write(CreateTestFrame(startTicks + i * TimeSpan.FromMilliseconds(10).Ticks, i));
        }

        // Request range before buffer start
        var rangeStartTicks = startTicks - TimeSpan.FromSeconds(5).Ticks;
        var rangeEndTicks = startTicks - TimeSpan.FromSeconds(4).Ticks;

        var segment = buffer.ReadRange(rangeStartTicks, rangeEndTicks);

        segment.Should().BeNull();
    }

    [Fact]
    public void ReadRange_InvalidRange_ReturnsNull()
    {
        var buffer = new RingBufferService(10);
        var ticks = DateTime.UtcNow.Ticks;

        buffer.Write(CreateTestFrame(ticks, 0));

        // End before start
        var segment = buffer.ReadRange(ticks + 1000, ticks);

        segment.Should().BeNull();
    }

    #endregion

    #region TTS Marking

    [Fact]
    public void ReadRange_WithTtsFrames_MarksContainsTtsAudio()
    {
        var buffer = new RingBufferService(10);
        var startTicks = DateTime.UtcNow.Ticks;

        // Write 100 frames, frames 30-49 are TTS
        for (int i = 0; i < 100; i++)
        {
            var isTts = i >= 30 && i < 50;
            var frame = CreateTestFrame(startTicks + i * TimeSpan.FromMilliseconds(10).Ticks, i, isTts);
            buffer.Write(frame);
        }

        // Read range that includes TTS frames
        var rangeStart = startTicks + TimeSpan.FromMilliseconds(350).Ticks;
        var rangeEnd = startTicks + TimeSpan.FromMilliseconds(450).Ticks;

        var segment = buffer.ReadRange(rangeStart, rangeEnd);

        segment.Should().NotBeNull();
        segment!.Value.ContainsTtsAudio.Should().BeTrue();
        segment.Value.TtsFrameCount.Should().BeGreaterThan(0);
    }

    [Fact]
    public void ReadRange_NoTtsFrames_ReportsFalse()
    {
        var buffer = new RingBufferService(10);
        var startTicks = DateTime.UtcNow.Ticks;

        // Write 100 frames, none are TTS
        for (int i = 0; i < 100; i++)
        {
            buffer.Write(CreateTestFrame(startTicks + i * TimeSpan.FromMilliseconds(10).Ticks, i, false));
        }

        var segment = buffer.ReadLastSeconds(0.5);

        segment.Should().NotBeNull();
        segment!.Value.ContainsTtsAudio.Should().BeFalse();
        segment.Value.TtsFrameCount.Should().Be(0);
    }

    #endregion

    #region Clear

    [Fact]
    public void Clear_ResetsAllState()
    {
        var buffer = new RingBufferService(10);
        var startTicks = DateTime.UtcNow.Ticks;

        // Write some frames
        for (int i = 0; i < 100; i++)
        {
            buffer.Write(CreateTestFrame(startTicks + i * TimeSpan.FromMilliseconds(10).Ticks, i));
        }

        buffer.Clear();

        buffer.FrameCount.Should().Be(0);
        buffer.FillLevel.Should().Be(0);
        buffer.OldestTimestampTicks.Should().BeNull();
        buffer.NewestTimestampTicks.Should().BeNull();
    }

    [Fact]
    public void Clear_EmptyBuffer_NoException()
    {
        var buffer = new RingBufferService(10);

        Action act = () => buffer.Clear();

        act.Should().NotThrow();
        buffer.FrameCount.Should().Be(0);
    }

    [Fact]
    public void Clear_AfterClear_CanWriteNewFrames()
    {
        var buffer = new RingBufferService(10);
        var startTicks = DateTime.UtcNow.Ticks;

        // Write, clear, write again
        buffer.Write(CreateTestFrame(startTicks, 1));
        buffer.Clear();
        buffer.Write(CreateTestFrame(startTicks + 1000, 2));

        buffer.FrameCount.Should().Be(1);
        buffer.NewestTimestampTicks.Should().Be(startTicks + 1000);
    }

    [Fact]
    public void ReadRange_AfterClear_ReturnsNull()
    {
        var buffer = new RingBufferService(10);
        var startTicks = DateTime.UtcNow.Ticks;

        // Write some frames
        for (int i = 0; i < 100; i++)
        {
            buffer.Write(CreateTestFrame(startTicks + i * TimeSpan.FromMilliseconds(10).Ticks, i));
        }

        buffer.Clear();

        var segment = buffer.ReadRange(startTicks, startTicks + TimeSpan.FromSeconds(1).Ticks);

        segment.Should().BeNull();
    }

    [Fact]
    public void Clear_ConcurrentAccess_ThreadSafe()
    {
        var buffer = new RingBufferService(10);
        var startTicks = DateTime.UtcNow.Ticks;
        var cts = new CancellationTokenSource(TimeSpan.FromSeconds(2));

        // Writer task
        var writeTask = Task.Run(() =>
        {
            int i = 0;
            while (!cts.Token.IsCancellationRequested)
            {
                try
                {
                    buffer.Write(CreateTestFrame(startTicks + i * TimeSpan.FromMilliseconds(1).Ticks, i));
                    i++;
                }
                catch { /* Ignore during concurrent clear */ }
            }
        });

        // Clear task
        var clearTask = Task.Run(() =>
        {
            while (!cts.Token.IsCancellationRequested)
            {
                buffer.Clear();
                Thread.Sleep(50);
            }
        });

        Action act = () => Task.WaitAll([writeTask, clearTask]);

        act.Should().NotThrow();
    }

    #endregion

    #region Thread Safety

    [Fact]
    public void Write_ConcurrentAccess_ThreadSafe()
    {
        var buffer = new RingBufferService(10);
        var startTicks = DateTime.UtcNow.Ticks;

        var tasks = Enumerable.Range(0, 10).Select(threadNum =>
            Task.Run(() =>
            {
                for (int i = 0; i < 100; i++)
                {
                    var seqNum = threadNum * 1000 + i;
                    var ticks = startTicks + seqNum * TimeSpan.FromMilliseconds(1).Ticks;
                    buffer.Write(CreateTestFrame(ticks, seqNum));
                }
            })
        );

        Action act = () => Task.WaitAll(tasks.ToArray());

        act.Should().NotThrow();
        buffer.FrameCount.Should().BeGreaterThan(0);
    }

    [Fact]
    public void ReadWrite_ConcurrentAccess_ThreadSafe()
    {
        var buffer = new RingBufferService(10);
        var startTicks = DateTime.UtcNow.Ticks;
        var cts = new CancellationTokenSource(TimeSpan.FromSeconds(2));

        // Writer task
        var writeTask = Task.Run(() =>
        {
            int i = 0;
            while (!cts.Token.IsCancellationRequested)
            {
                buffer.Write(CreateTestFrame(startTicks + i * TimeSpan.FromMilliseconds(1).Ticks, i));
                i++;
            }
        });

        // Reader tasks
        var readTasks = Enumerable.Range(0, 5).Select(idx =>
            Task.Run(() =>
            {
                while (!cts.Token.IsCancellationRequested)
                {
                    var seg = buffer.ReadLastSeconds(0.1);
                    var fill = buffer.FillLevel;
                    var count = buffer.FrameCount;
                }
            })
        );

        Action act = () => Task.WaitAll([writeTask, .. readTasks]);

        act.Should().NotThrow();
    }

    #endregion

    #region Wraparound

    [Fact]
    public void ReadLastSeconds_AfterWraparound_ReturnsCorrectData()
    {
        var buffer = new RingBufferService(1); // 1 second = 100 frames
        var startTicks = DateTime.UtcNow.Ticks;

        // Write 200 frames (2x capacity) to ensure wraparound
        for (int i = 0; i < 200; i++)
        {
            buffer.Write(CreateTestFrame(startTicks + i * TimeSpan.FromMilliseconds(10).Ticks, i));
        }

        var segment = buffer.ReadLastSeconds(0.5);

        segment.Should().NotBeNull();
        segment!.Value.Samples.Length.Should().Be(50 * AudioFormat.SamplesPerFrame);
    }

    #endregion

    #region Helper Methods

    private static AudioFrame CreateTestFrame(long timestampTicks, int sequenceNumber = 0, bool isTtsActive = false)
    {
        var samples = new short[AudioFormat.SamplesPerFrame];
        // Fill with some test pattern
        for (int i = 0; i < samples.Length; i++)
        {
            samples[i] = (short)(sequenceNumber % 100);
        }

        return new AudioFrame
        {
            Samples = samples,
            TimestampTicks = timestampTicks,
            IsTtsActive = isTtsActive,
            SequenceNumber = sequenceNumber
        };
    }

    #endregion
}
