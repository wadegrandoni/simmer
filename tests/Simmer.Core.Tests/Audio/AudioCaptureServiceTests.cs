using FluentAssertions;
using Simmer.Core.Audio;
using Simmer.Core.Tests.Helpers;

namespace Simmer.Core.Tests.Audio;

/// <summary>Runs only on a computer that has a microphone.</summary>
public sealed class MicrophoneFactAttribute : FactAttribute
{
    public MicrophoneFactAttribute()
    {
        using var service = new AudioCaptureService(TestLogger.CreateNull());
        if (service.GetAvailableDevices().Count == 0) Skip = "No microphone.";
    }
}

public sealed class AudioCaptureServiceTests
{
    /// <summary>
    /// The app stops the microphone after every call. Now and then that froze it: stopping held a lock while
    /// waiting for the recording thread, which needed the same lock to finish the frame it was working on.
    /// </summary>
    [MicrophoneFact]
    public async Task StopCapture_WhileAFrameIsBeingProcessed_DoesNotDeadlock()
    {
        var service = new AudioCaptureService(TestLogger.CreateNull());
        using var frameArrived = new ManualResetEventSlim();
        service.FrameCaptured += (_, _) =>
        {
            frameArrived.Set();
            Thread.Sleep(300); // long enough for StopCapture to be waiting for this thread
            _ = service.CurrentLevel;
        };

        service.StartCapture();
        frameArrived.Wait(TimeSpan.FromSeconds(10)).Should().BeTrue("the microphone should deliver audio");
        var stop = Task.Run(service.StopCapture);

        (await Task.WhenAny(stop, Task.Delay(TimeSpan.FromSeconds(10)))).Should().BeSameAs(stop, "it must not freeze");
        await stop;
        service.IsCapturing.Should().BeFalse();
    }

    [MicrophoneFact]
    public void StartCapture_StraightAfterStopping_DeliversAudioAgain()
    {
        using var service = new AudioCaptureService(TestLogger.CreateNull());
        var frames = 0;
        service.FrameCaptured += (_, _) => Interlocked.Increment(ref frames);

        for (var i = 0; i < 10; i++)
        {
            service.StartCapture();
            var before = Volatile.Read(ref frames);
            SpinWait.SpinUntil(() => Volatile.Read(ref frames) > before + 5, TimeSpan.FromSeconds(5)).Should().BeTrue($"cycle {i}");
            service.StopCapture();
        }
    }
}
