using FluentAssertions;
using Simmer.Core.Tests.Fakes;
using Simmer.Core.Timing;

namespace Simmer.Core.Tests.Timing;

public class PttAwareTimingProviderTests
{
    [Fact]
    public void SendStartPulse_WhenPttNotHeld_SendsImmediately()
    {
        var fakeTiming = new FakeTimingProvider();
        var fakePtt = new FakePttStateProvider { IsPttHeld = false };
        var sut = new PttAwareTimingProvider(fakeTiming, fakePtt);

        sut.SendStartPulse();

        fakeTiming.StartPulses.Should().Be(1);
    }

    [Fact]
    public void SendFinishPulse_WhenPttNotHeld_SendsImmediately()
    {
        var fakeTiming = new FakeTimingProvider();
        var fakePtt = new FakePttStateProvider { IsPttHeld = false };
        var sut = new PttAwareTimingProvider(fakeTiming, fakePtt);

        sut.SendFinishPulse();

        fakeTiming.FinishPulses.Should().Be(1);
    }

    [Fact]
    public async Task SendStartPulseAsync_WhenPttNotHeld_SendsImmediately()
    {
        var fakeTiming = new FakeTimingProvider();
        var fakePtt = new FakePttStateProvider { IsPttHeld = false };
        var sut = new PttAwareTimingProvider(fakeTiming, fakePtt);

        await sut.SendStartPulseAsync();

        fakeTiming.StartPulses.Should().Be(1);
    }

    [Fact]
    public async Task SendFinishPulseAsync_WhenPttNotHeld_SendsImmediately()
    {
        var fakeTiming = new FakeTimingProvider();
        var fakePtt = new FakePttStateProvider { IsPttHeld = false };
        var sut = new PttAwareTimingProvider(fakeTiming, fakePtt);

        await sut.SendFinishPulseAsync();

        fakeTiming.FinishPulses.Should().Be(1);
    }

    [Fact]
    public async Task SendStartPulseAsync_WhenPttHeld_WaitsForRelease()
    {
        var fakeTiming = new FakeTimingProvider();
        var fakePtt = new FakePttStateProvider { IsPttHeld = true };
        var sut = new PttAwareTimingProvider(fakeTiming, fakePtt);

        var sendTask = sut.SendStartPulseAsync();
        await Task.Delay(50);
        fakeTiming.StartPulses.Should().Be(0, "pulse should not be sent while PTT is held");

        fakePtt.SimulateRelease();
        await sendTask;

        fakeTiming.StartPulses.Should().Be(1);
    }

    [Fact]
    public async Task SendFinishPulseAsync_WhenPttHeld_WaitsForRelease()
    {
        var fakeTiming = new FakeTimingProvider();
        var fakePtt = new FakePttStateProvider { IsPttHeld = true };
        var sut = new PttAwareTimingProvider(fakeTiming, fakePtt);

        var sendTask = sut.SendFinishPulseAsync();
        await Task.Delay(50);
        fakeTiming.FinishPulses.Should().Be(0, "pulse should not be sent while PTT is held");

        fakePtt.SimulateRelease();
        await sendTask;

        fakeTiming.FinishPulses.Should().Be(1);
    }

    [Fact]
    public void IsTargetWindowAvailable_DelegatesToInner()
    {
        var fakeTiming = new FakeTimingProvider();
        var fakePtt = new FakePttStateProvider();
        var sut = new PttAwareTimingProvider(fakeTiming, fakePtt);

        sut.IsTargetWindowAvailable().Should().BeTrue();
    }

    [Fact]
    public void GetTargetWindowTitle_DelegatesToInner()
    {
        var fakeTiming = new FakeTimingProvider();
        var fakePtt = new FakePttStateProvider();
        var sut = new PttAwareTimingProvider(fakeTiming, fakePtt);

        sut.GetTargetWindowTitle().Should().Be("Fake Split Second");
    }

    [Fact]
    public void Constructor_ThrowsOnNullInner()
    {
        var fakePtt = new FakePttStateProvider();

        var act = () => new PttAwareTimingProvider(null!, fakePtt);

        act.Should().Throw<ArgumentNullException>().WithParameterName("inner");
    }

    [Fact]
    public void Constructor_ThrowsOnNullPttProvider()
    {
        var fakeTiming = new FakeTimingProvider();

        var act = () => new PttAwareTimingProvider(fakeTiming, null!);

        act.Should().Throw<ArgumentNullException>().WithParameterName("pttStateProvider");
    }
}
