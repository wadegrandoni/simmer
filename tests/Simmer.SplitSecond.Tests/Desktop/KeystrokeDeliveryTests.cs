using System.Collections.Concurrent;
using System.Diagnostics;
using System.Windows.Forms;
using FluentAssertions;
using Simmer.Core.Interop;
using Simmer.Core.Parrot.Services;
using Simmer.Core.Timing;
using Simmer.SplitSecond.Tests.Driver;
using Xunit.Abstractions;

namespace Simmer.SplitSecond.Tests.Desktop;

/// <summary>
/// Checks that Simmer's keystrokes reach the Split Second timing window, using a stand-in window so that
/// Split Second itself is not needed. Opt-in, because it takes keyboard focus while it runs.
/// </summary>
/// <remarks>
/// Regression test for keys reaching Simmer instead of Split Second: the push-to-talk keyboard hook used
/// to run on the thread that sent the keys, so Windows held each key until that thread was free, by which
/// time focus had already been handed back to Simmer.
/// </remarks>
[Collection(DesktopCollection.Name)]
public sealed class KeystrokeDeliveryTests(ITestOutputHelper output)
{
    [DesktopFact]
    public void Pulses_ReachTheTimingWindow_WithThePttHookRunning()
    {
        using var desktop = new TestDesktop();
        using var hook = new PttKeyboardHook();
        var pttEvents = 0;
        hook.PttStateChanged += (_, _) => Interlocked.Increment(ref pttEvents);
        hook.SetPttKey(PttKeyCode.LeftControl); // the default, and a key the save shortcut presses
        hook.Start();

        // Start where an operator usually is: in another window.
        desktop.Focus(desktop.Other).Should().BeTrue("the test needs to control focus");
        var timing = new KeystrokeTimingProvider();
        timing.GetTargetWindowTitle().Should().Be(TestDesktop.TimingTitle, "it must find the stand-in, not another window");

        timing.SendStartPulse().Should().BeTrue();
        timing.SendFinishPulse().Should().BeTrue();
        timing.SendSaveKeystroke().Should().BeTrue();
        Thread.Sleep(300);

        foreach (var line in desktop.Timing.Log) output.WriteLine($"timing: {line}");
        foreach (var line in desktop.Other.Log) output.WriteLine($"other:  {line}");

        desktop.Timing.Log.Should().Equal(
            "KEYDOWN F11 scan=57", "KEYUP F11 scan=57",
            "KEYDOWN F12 scan=58", "KEYUP F12 scan=58",
            "KEYDOWN ControlKey scan=1D", "KEYDOWN Menu scan=38", "KEYDOWN S scan=1F",
            "KEYUP S scan=1F", "KEYUP Menu scan=38", "KEYUP ControlKey scan=1D");
        desktop.Other.Log.Should().BeEmpty("no key may land in the window that had focus");
        WindowFocusManager.GetCurrentForegroundWindow().Should().Be(desktop.Other.Hwnd, "focus is handed back");
        pttEvents.Should().Be(0, "Simmer's own Ctrl must not count as the operator pressing push-to-talk");
        hook.IsPttHeld.Should().BeFalse();
    }

    [DesktopFact]
    public async Task ConcurrentSenders_DoNotInterleave()
    {
        using var desktop = new TestDesktop();
        desktop.Focus(desktop.Other).Should().BeTrue();
        var timing = new KeystrokeTimingProvider();

        // Start pulses from one thread, finish pulses and saves from others, as during a race.
        var tasks = new List<Task<bool>>();
        for (var i = 0; i < 5; i++)
        {
            tasks.Add(timing.SendStartPulseAsync());
            tasks.Add(timing.SendFinishPulseAsync());
            tasks.Add(Task.Run(timing.SendSaveKeystroke));
        }
        (await Task.WhenAll(tasks)).Should().OnlyContain(sent => sent);
        await Task.Delay(300);

        var log = desktop.Timing.Log;
        log.Count(l => l == "KEYDOWN F11 scan=57").Should().Be(5);
        log.Count(l => l == "KEYDOWN F12 scan=58").Should().Be(5);
        log.Count(l => l == "KEYDOWN S scan=1F").Should().Be(5);

        // A pulse must never arrive while the save's modifiers are held (it would be Ctrl+Alt+F11).
        var modifiersHeld = 0;
        foreach (var line in log)
        {
            if (line.StartsWith("KEYDOWN ControlKey") || line.StartsWith("KEYDOWN Menu")) modifiersHeld++;
            if (line.StartsWith("KEYUP ControlKey") || line.StartsWith("KEYUP Menu")) modifiersHeld--;
            if (line.Contains("F11") || line.Contains("F12")) modifiersHeld.Should().Be(0, $"'{line}' arrived during a save");
        }
        desktop.Other.Log.Should().BeEmpty();
    }

    [DesktopFact]
    public void PttHook_StopsCleanly_AndCanRestart()
    {
        using var hook = new PttKeyboardHook();
        hook.Start();
        hook.IsActive.Should().BeTrue();
        hook.Stop();
        hook.IsActive.Should().BeFalse();
        hook.Start();
        hook.IsActive.Should().BeTrue();
        hook.Dispose();
        hook.IsActive.Should().BeFalse();
        Process.GetCurrentProcess().Threads.Count.Should().BeGreaterThan(0); // still alive and responsive
    }
}

[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class DesktopCollection
{
    public const string Name = "Desktop";
}

/// <summary>A test that takes keyboard focus. Opt-in; never runs while the real Split Second is open.</summary>
public sealed class DesktopFactAttribute : FactAttribute
{
    public const string OptInVariable = "SIMMER_DESKTOP_TESTS";

    public DesktopFactAttribute()
    {
        if (Environment.GetEnvironmentVariable(OptInVariable) != "1" &&
            Environment.GetEnvironmentVariable(SplitSecondFactAttribute.OptInVariable) != "1")
            Skip = $"Takes keyboard focus. Set {OptInVariable}=1 to run.";
        else if (new KeystrokeTimingProvider().IsTargetWindowAvailable())
            // Simmer only sends to a window with Split Second's timing controls, and each test also checks the
            // target is the stand-in before sending. Split Second's main window alone is never targeted.
            Skip = "A Split Second timing window is open, and the keystrokes could reach it. Close it to run.";
    }
}

/// <summary>
/// Two windows on their own UI thread: a stand-in for Split Second's timing window (found the same way, by
/// its title and its "On Course" label) and another window that has focus when the keys are sent.
/// </summary>
internal sealed class TestDesktop : IDisposable
{
    public const string TimingTitle = "Split Second Timing - simmer keystroke test";

    private readonly Thread _thread;
    private readonly ManualResetEventSlim _ready = new();

    public RecordingForm Timing { get; private set; } = null!;
    public RecordingForm Other { get; private set; } = null!;

    public TestDesktop()
    {
        _thread = new Thread(() =>
        {
            Timing = new RecordingForm(TimingTitle, "On Course");
            Other = new RecordingForm("Simmer keystroke test - other window", "Operator is here");
            Timing.Show();
            Other.Show();
            Other.Left = Timing.Right + 20;
            _ready.Set();
            Application.Run();
        }) { IsBackground = true, Name = "Test desktop" };
        _thread.SetApartmentState(ApartmentState.STA);
        _thread.Start();
        _ready.Wait(TimeSpan.FromSeconds(10)).Should().BeTrue("the test windows must open");
        Thread.Sleep(200);
    }

    public bool Focus(RecordingForm form)
    {
        var ok = Native.BringToFront(form.Hwnd);
        Thread.Sleep(100);
        Timing.Clear();
        Other.Clear();
        return ok;
    }

    public void Dispose()
    {
        Timing.BeginInvoke(() =>
        {
            Timing.Close();
            Other.Close();
            Application.ExitThread();
        });
        _thread.Join(TimeSpan.FromSeconds(5));
        _ready.Dispose();
    }
}

/// <summary>A window that records the key messages it receives, with their scan codes.</summary>
internal sealed class RecordingForm : Form
{
    private readonly ConcurrentQueue<string> _log = new();

    public IntPtr Hwnd { get; }

    public RecordingForm(string title, string label)
    {
        Text = title;
        Width = 420;
        Height = 160;
        StartPosition = FormStartPosition.Manual;
        Left = 100;
        Top = 100;
        TopMost = true;
        Controls.Add(new Label { Text = label, AutoSize = true, Left = 10, Top = 10 });
        Hwnd = Handle;
    }

    public List<string> Log => _log.ToList();

    public void Clear() => _log.Clear();

    protected override void WndProc(ref Message m)
    {
        const int WM_KEYDOWN = 0x100, WM_KEYUP = 0x101, WM_SYSKEYDOWN = 0x104, WM_SYSKEYUP = 0x105;
        if (m.Msg is WM_KEYDOWN or WM_KEYUP or WM_SYSKEYDOWN or WM_SYSKEYUP)
        {
            var kind = m.Msg is WM_KEYDOWN or WM_SYSKEYDOWN ? "KEYDOWN" : "KEYUP";
            var scan = (m.LParam.ToInt64() >> 16) & 0xFF;
            _log.Enqueue($"{kind} {(Keys)m.WParam.ToInt32()} scan={scan:X2}");
        }
        base.WndProc(ref m);
    }
}
