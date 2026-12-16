using FluentAssertions;
using Moq;
using Simmer.Core.Audio;
using Simmer.Core.Parrot.Configuration;
using Simmer.Core.Parrot.Services;
using Simmer.Core.Parrot.Types;
using Simmer.Core.Simulation;
using Simmer.Core.Tests.Helpers;

namespace Simmer.Core.Tests.Parrot.Services;

public class ParrotWindowManagerTests
{
    private readonly ParrotConfiguration _config = new();

    #region CreateWindow

    [Fact]
    public void CreateWindow_ReturnsWindowWithCorrectProperties()
    {
        var manager = new ParrotWindowManager(TestLogger.CreateNull(), _config);
        var expectedCall = CreateStartCall(5, 6);
        var promptDuration = TimeSpan.FromSeconds(2);

        var window = manager.CreateWindow(expectedCall, promptDuration);

        window.Should().NotBeNull();
        window.Id.Should().NotBeEmpty();
        window.ExpectedCall.Should().Be(expectedCall);
        window.PromptDuration.Should().Be(promptDuration);
        window.State.Should().Be(ParrotWindowState.Pending);
    }

    [Fact]
    public void CreateWindow_WindowDuration_UsesConfiguredListeningWindowSeconds()
    {
        var manager = new ParrotWindowManager(TestLogger.CreateNull(), _config);
        var promptDuration = TimeSpan.FromSeconds(1.5);

        var window = manager.CreateWindow(CreateStartCall(1, 2), promptDuration);

        // WindowDuration is now a fixed value from config, not prompt + 2s
        window.WindowDuration.Should().Be(TimeSpan.FromSeconds(_config.ListeningWindowSeconds));
    }

    [Fact]
    public void CreateWindow_FirstWindow_IsReadyToActivate()
    {
        var manager = new ParrotWindowManager(TestLogger.CreateNull(), _config);

        manager.CreateWindow(CreateStartCall(1, 2), TimeSpan.FromSeconds(1));

        manager.QueuedWindowCount.Should().Be(1);
        manager.ActiveWindow.Should().BeNull();
    }

    [Fact]
    public void CreateWindow_MultipleWindows_QueuesSubsequent()
    {
        var manager = new ParrotWindowManager(TestLogger.CreateNull(), _config);

        var window1 = manager.CreateWindow(CreateStartCall(1, 2), TimeSpan.FromSeconds(1));
        var window2 = manager.CreateWindow(CreateSightCall(3), TimeSpan.FromSeconds(1));
        var window3 = manager.CreateWindow(CreateCrossCall(4), TimeSpan.FromSeconds(1));

        manager.QueuedWindowCount.Should().Be(3);
    }

    #endregion

    #region OnPromptEnded

    [Fact]
    public void OnPromptEnded_ActivatesWindowForMatchingPromptId()
    {
        var manager = new ParrotWindowManager(TestLogger.CreateNull(), _config);
        var expectedCall = CreateStartCall(1, 2);
        var window = manager.CreateWindow(expectedCall, TimeSpan.FromSeconds(1));

        manager.OnPromptEnded(DateTime.UtcNow.Ticks, expectedCall.PromptId);

        manager.ActiveWindow.Should().NotBeNull();
        manager.ActiveWindow!.Id.Should().Be(window.Id);
        manager.ActiveWindow.State.Should().Be(ParrotWindowState.Active);
        manager.ActiveWindow.StartTime.Should().NotBeNull();
    }

    [Fact]
    public void OnPromptEnded_RaisesWindowActivatedEvent()
    {
        var manager = new ParrotWindowManager(TestLogger.CreateNull(), _config);
        var expectedCall = CreateStartCall(1, 2);
        var window = manager.CreateWindow(expectedCall, TimeSpan.FromSeconds(1));
        ParrotWindow? activatedWindow = null;

        manager.WindowActivated += (s, e) => activatedWindow = e.Window;
        manager.OnPromptEnded(DateTime.UtcNow.Ticks, expectedCall.PromptId);

        activatedWindow.Should().NotBeNull();
        activatedWindow!.Id.Should().Be(window.Id);
    }

    [Fact]
    public void OnPromptEnded_WithActiveWindow_DoesNotActivateAnother()
    {
        var manager = new ParrotWindowManager(TestLogger.CreateNull(), _config);
        var call1 = CreateStartCall(1, 2);
        var call2 = CreateSightCall(3);
        manager.CreateWindow(call1, TimeSpan.FromSeconds(1));
        manager.CreateWindow(call2, TimeSpan.FromSeconds(1));

        manager.OnPromptEnded(DateTime.UtcNow.Ticks, call1.PromptId);
        var activeId = manager.ActiveWindow!.Id;

        // Second call should not change active window (even with different promptId)
        manager.OnPromptEnded(DateTime.UtcNow.Ticks, call2.PromptId);

        manager.ActiveWindow!.Id.Should().Be(activeId);
    }

    [Fact]
    public void OnPromptEnded_NoPendingWindows_DoesNothing()
    {
        var manager = new ParrotWindowManager(TestLogger.CreateNull(), _config);

        // Should not throw
        manager.OnPromptEnded(DateTime.UtcNow.Ticks, Guid.NewGuid());

        manager.ActiveWindow.Should().BeNull();
    }

    [Fact]
    public void OnPromptEnded_WrongPromptId_DoesNotActivateWindow()
    {
        var manager = new ParrotWindowManager(TestLogger.CreateNull(), _config);
        var expectedCall = CreateStartCall(1, 2);
        manager.CreateWindow(expectedCall, TimeSpan.FromSeconds(1));

        // Call with wrong promptId
        manager.OnPromptEnded(DateTime.UtcNow.Ticks, Guid.NewGuid());

        // Window should still be pending, not activated
        manager.ActiveWindow.Should().BeNull();
        manager.QueuedWindowCount.Should().Be(1);
    }

    #endregion

    #region CloseActiveWindow

    [Fact]
    public void CloseActiveWindow_WithActiveWindow_ClosesIt()
    {
        var manager = new ParrotWindowManager(TestLogger.CreateNull(), _config);
        var mockBuffer = CreateMockRingBuffer();
        var expectedCall = CreateStartCall(1, 2);
        manager.CreateWindow(expectedCall, TimeSpan.FromSeconds(1));
        manager.OnPromptEnded(DateTime.UtcNow.Ticks, expectedCall.PromptId);

        manager.CloseActiveWindow(mockBuffer.Object);

        manager.ActiveWindow.Should().BeNull();
    }

    [Fact]
    public void CloseActiveWindow_RaisesWindowReadyEvent()
    {
        var manager = new ParrotWindowManager(TestLogger.CreateNull(), _config);
        var mockBuffer = CreateMockRingBuffer();
        var expectedCall = CreateStartCall(1, 2);
        manager.CreateWindow(expectedCall, TimeSpan.FromSeconds(1));
        manager.OnPromptEnded(DateTime.UtcNow.Ticks, expectedCall.PromptId);
        ParrotWindow? readyWindow = null;

        manager.WindowReady += (s, e) => readyWindow = e.Window;
        manager.CloseActiveWindow(mockBuffer.Object);

        readyWindow.Should().NotBeNull();
        readyWindow!.State.Should().Be(ParrotWindowState.Closed);
    }

    [Fact]
    public void CloseActiveWindow_ExtractsAudioFromBuffer()
    {
        var manager = new ParrotWindowManager(TestLogger.CreateNull(), _config);
        var samples = new short[1600];
        var mockBuffer = CreateMockRingBuffer(samples);
        var expectedCall = CreateStartCall(1, 2);
        manager.CreateWindow(expectedCall, TimeSpan.FromSeconds(1));
        manager.OnPromptEnded(DateTime.UtcNow.Ticks, expectedCall.PromptId);
        short[]? capturedAudio = null;

        manager.WindowReady += (s, e) => capturedAudio = e.AudioSamples;
        manager.CloseActiveWindow(mockBuffer.Object);

        capturedAudio.Should().NotBeNull();
        capturedAudio!.Length.Should().BeGreaterThan(0);
    }

    [Fact]
    public void CloseActiveWindow_NoActiveWindow_DoesNothing()
    {
        var manager = new ParrotWindowManager(TestLogger.CreateNull(), _config);
        var mockBuffer = CreateMockRingBuffer();
        var eventRaised = false;

        manager.WindowReady += (s, e) => eventRaised = true;

        // Should not throw
        manager.CloseActiveWindow(mockBuffer.Object);

        eventRaised.Should().BeFalse();
    }

    [Fact]
    public void CloseActiveWindow_SetsEndTime()
    {
        var manager = new ParrotWindowManager(TestLogger.CreateNull(), _config);
        var mockBuffer = CreateMockRingBuffer();
        var expectedCall = CreateStartCall(1, 2);
        manager.CreateWindow(expectedCall, TimeSpan.FromSeconds(1));
        manager.OnPromptEnded(DateTime.UtcNow.Ticks, expectedCall.PromptId);
        ParrotWindow? readyWindow = null;

        manager.WindowReady += (s, e) => readyWindow = e.Window;
        manager.CloseActiveWindow(mockBuffer.Object);

        readyWindow!.EndTime.Should().NotBeNull();
    }

    #endregion

    #region CompleteWindow

    [Fact]
    public void CompleteWindow_SetsScoreAndState()
    {
        var manager = new ParrotWindowManager(TestLogger.CreateNull(), _config);
        var mockBuffer = CreateMockRingBuffer();
        var expectedCall = CreateStartCall(1, 2);
        var window = manager.CreateWindow(expectedCall, TimeSpan.FromSeconds(1));
        manager.OnPromptEnded(DateTime.UtcNow.Ticks, expectedCall.PromptId);
        manager.CloseActiveWindow(mockBuffer.Object);

        var scoreExpectedCall = CreateStartCall(1, 2);
        var score = new ParrotScore
        {
            Passed = true,
            Reason = "OK",
            CallType = ParrotType.StartCall,
            TranscribedText = "1 on 2 in",
            NormalizedText = "1 on 2 in",
            ExpectedCall = scoreExpectedCall,
            TranscriptionTime = TimeSpan.FromMilliseconds(100),
            WindowDuration = TimeSpan.FromSeconds(3),
            Timestamp = DateTime.UtcNow
        };

        manager.CompleteWindow(window.Id, score);

        window.State.Should().Be(ParrotWindowState.Completed);
        window.Score.Should().NotBeNull();
        window.Score!.Value.Passed.Should().BeTrue();
    }

    [Fact]
    public void CompleteWindow_UnknownId_DoesNotThrow()
    {
        var manager = new ParrotWindowManager(TestLogger.CreateNull(), _config);
        var expectedCall = CreateStartCall(1, 2);
        var score = new ParrotScore
        {
            Passed = true,
            Reason = "OK",
            CallType = ParrotType.StartCall,
            TranscribedText = "1 on 2 in",
            NormalizedText = "1 on 2 in",
            ExpectedCall = expectedCall,
            TranscriptionTime = TimeSpan.FromMilliseconds(100),
            WindowDuration = TimeSpan.FromSeconds(3),
            Timestamp = DateTime.UtcNow
        };

        Action act = () => manager.CompleteWindow(Guid.NewGuid(), score);

        act.Should().NotThrow();
    }

    #endregion

    #region Reset

    [Fact]
    public void Reset_ClearsAllState()
    {
        var manager = new ParrotWindowManager(TestLogger.CreateNull(), _config);
        var call1 = CreateStartCall(1, 2);
        manager.CreateWindow(call1, TimeSpan.FromSeconds(1));
        manager.CreateWindow(CreateSightCall(3), TimeSpan.FromSeconds(1));
        manager.OnPromptEnded(DateTime.UtcNow.Ticks, call1.PromptId);

        manager.Reset();

        manager.ActiveWindow.Should().BeNull();
        manager.QueuedWindowCount.Should().Be(0);
    }

    #endregion

    #region Queue Behavior

    [Fact]
    public void Queue_ActivatesCorrectWindowByPromptId()
    {
        var manager = new ParrotWindowManager(TestLogger.CreateNull(), _config);
        var mockBuffer = CreateMockRingBuffer();

        var call1 = CreateStartCall(1, 2);
        var call2 = CreateSightCall(3);
        var window1 = manager.CreateWindow(call1, TimeSpan.FromSeconds(1));
        var window2 = manager.CreateWindow(call2, TimeSpan.FromSeconds(1));

        // Activate first window using its promptId
        manager.OnPromptEnded(DateTime.UtcNow.Ticks, call1.PromptId);
        manager.ActiveWindow!.Id.Should().Be(window1.Id);

        // Close first window
        manager.CloseActiveWindow(mockBuffer.Object);

        // Second window should be pending but not active until its OnPromptEnded
        manager.ActiveWindow.Should().BeNull();
        manager.QueuedWindowCount.Should().Be(1);

        // Activate second window using its specific promptId
        manager.OnPromptEnded(DateTime.UtcNow.Ticks, call2.PromptId);
        manager.ActiveWindow!.Id.Should().Be(window2.Id);
    }

    #endregion

    #region AbortActiveWindow

    [Fact]
    public void AbortActiveWindow_WithActiveWindow_ReturnsWindow()
    {
        var manager = new ParrotWindowManager(TestLogger.CreateNull(), _config);
        var expectedCall = CreateStartCall(1, 2);
        var window = manager.CreateWindow(expectedCall, TimeSpan.FromSeconds(1));
        manager.OnPromptEnded(DateTime.UtcNow.Ticks, expectedCall.PromptId);

        var aborted = manager.AbortActiveWindow();

        aborted.Should().NotBeNull();
        aborted!.Id.Should().Be(window.Id);
        manager.ActiveWindow.Should().BeNull();
    }

    [Fact]
    public void AbortActiveWindow_NoActiveWindow_ReturnsNull()
    {
        var manager = new ParrotWindowManager(TestLogger.CreateNull(), _config);

        var aborted = manager.AbortActiveWindow();

        aborted.Should().BeNull();
    }

    [Fact]
    public void AbortActiveWindow_SetsEndTimeAndCompletedState()
    {
        var manager = new ParrotWindowManager(TestLogger.CreateNull(), _config);
        var expectedCall = CreateStartCall(1, 2);
        manager.CreateWindow(expectedCall, TimeSpan.FromSeconds(1));
        manager.OnPromptEnded(DateTime.UtcNow.Ticks, expectedCall.PromptId);

        var aborted = manager.AbortActiveWindow();

        aborted!.State.Should().Be(ParrotWindowState.Completed);
        aborted.EndTime.Should().NotBeNull();
    }

    #endregion

    #region ClearPendingWindows

    [Fact]
    public void ClearPendingWindows_ClearsPendingWindows()
    {
        var manager = new ParrotWindowManager(TestLogger.CreateNull(), _config);
        var call1 = CreateStartCall(1, 2);
        manager.CreateWindow(call1, TimeSpan.FromSeconds(1));
        manager.CreateWindow(CreateSightCall(3), TimeSpan.FromSeconds(1));
        manager.OnPromptEnded(DateTime.UtcNow.Ticks, call1.PromptId);

        manager.ClearPendingWindows();

        manager.QueuedWindowCount.Should().Be(0);
        manager.ActiveWindow.Should().NotBeNull(); // Active window untouched
    }

    #endregion

    #region Helper Methods

    private static ExpectedCall CreateStartCall(int onBib, int inBib) => new()
    {
        Type = ParrotType.StartCall,
        ExpectedPhrase = $"{onBib} on, {inBib} in",
        PrimaryBib = new Bib(onBib),
        SecondaryBib = new Bib(inBib),
        PromptId = Guid.NewGuid()
    };

    private static ExpectedCall CreateSightCall(int bib) => new()
    {
        Type = ParrotType.FinishSight,
        ExpectedPhrase = $"sight {bib}",
        PrimaryBib = new Bib(bib),
        PromptId = Guid.NewGuid()
    };

    private static ExpectedCall CreateCrossCall(int bib) => new()
    {
        Type = ParrotType.FinishCross,
        ExpectedPhrase = $"cross {bib}",
        PrimaryBib = new Bib(bib),
        PromptId = Guid.NewGuid()
    };

    private static Mock<IRingBufferService> CreateMockRingBuffer(short[]? samples = null)
    {
        var mock = new Mock<IRingBufferService>();
        samples ??= new short[1600]; // Default 100ms of audio

        var segment = new TimestampedAudioSegment
        {
            Samples = samples,
            StartTimestampTicks = DateTime.UtcNow.Ticks - TimeSpan.FromSeconds(1).Ticks,
            EndTimestampTicks = DateTime.UtcNow.Ticks,
            ContainsTtsAudio = false,
            TtsFrameCount = 0
        };

        mock.Setup(b => b.ReadRange(It.IsAny<long>(), It.IsAny<long>()))
            .Returns(segment);

        return mock;
    }

    #endregion
}
