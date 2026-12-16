using System.Diagnostics;
using System.Text.RegularExpressions;

namespace Simmer.SplitSecond.Tests.Driver;

public sealed class SplitSecondException(string message) : Exception(message);

/// <summary>
/// Drives a real Split Second "National FIS" process (a Delphi VCL app) using window messages.
/// Everything here works without focus. The timing pulses are deliberately NOT sent from here:
/// tests send those through simmer's own <c>KeystrokeTimingProvider</c>, since that is what is under test.
/// </summary>
public sealed class SplitSecondDriver : IDisposable
{
    public const string ProcessName = "NationalFIS";

    /// <summary>All harness race files start with this, so that the harness never opens or deletes anything else.</summary>
    public const string ScratchPrefix = "simmer_e2e_";

    private const string MainFormClass = "TMainForm";
    private const string MessageFormClass = "TMessageForm";
    private const string FileDialogClass = "#32770";
    private const int VK_RETURN = 0x0D;
    private const int FileNameComboId = 1148; // cmb13, the file name box in the common Open dialog

    private readonly Process _process;
    private readonly string _artifactDir;
    private int _screenshots;

    public static string ExePath =>
        Environment.GetEnvironmentVariable("SPLITSECOND_EXE")
        ?? @"C:\Program Files (x86)\SplitSecond\National FIS\NationalFIS.exe";

    private SplitSecondDriver(Process process, string artifactDir)
    {
        _process = process;
        _artifactDir = artifactDir;
    }

    public static SplitSecondDriver Launch(string artifactDir)
    {
        // Split Second is single-instance, and an open copy may have a real race loaded. Never take it over.
        if (Process.GetProcessesByName(ProcessName).Length > 0)
            throw new SplitSecondException("Split Second is already running. Close it, then run these tests again.");

        Directory.CreateDirectory(artifactDir);
        var driver = new SplitSecondDriver(Process.Start(ExePath), artifactDir);
        try
        {
            driver.WaitFor(() => driver.MainForm != IntPtr.Zero, TimeSpan.FromSeconds(30), "main window");
            return driver;
        }
        catch
        {
            driver.Dispose();
            throw;
        }
    }

    public string Title => Native.Title(MainForm);

    /// <summary>E.g. "27.02 rev 3".</summary>
    public string Version => Regex.Match(Title, @"Scoring Software\s+(.+)$").Groups[1].Value;

    public IReadOnlyList<string> FileMenuCaptions => Native.MenuCaptions(MainForm, 0).ToList();

    private IntPtr MainForm => Find(MainFormClass);

    // The class name differs between one, two and three run layouts, so identify it by the title suffix.
    private IntPtr TimingForm => Windows().FirstOrDefault(
        w => Native.ClassName(w) != MainFormClass && Regex.IsMatch(Native.Title(w), @" - \d\w\w RUN$"));

    private IntPtr Dialog => Find(MessageFormClass);

    public bool IsTimingOpen => TimingForm != IntPtr.Zero && Native.IsWindowEnabled(TimingForm);

    /// <summary>
    /// Loads a race through File > Open. Split Second ignores command line arguments and instead reopens
    /// the user's last race, so this also proves that the scratch file really is the one loaded.
    /// </summary>
    /// <exception cref="SplitSecondException">Split Second refused the file.</exception>
    public void OpenRace(string path)
    {
        var name = Path.GetFileName(path);
        if (!name.StartsWith(ScratchPrefix, StringComparison.Ordinal))
            throw new ArgumentException($"Refusing to open '{name}': harness races must start with '{ScratchPrefix}'.");

        CloseTiming();
        Command("File", "Open Race");
        WaitFor(() => FileNameEdit() != IntPtr.Zero, TimeSpan.FromSeconds(10), "Open dialog");
        Thread.Sleep(300); // the shell dialog fills in its own default name shortly after appearing
        Native.SendMessageText(FileNameEdit(), Native.WM_SETTEXT, 0, path);
        Native.PostMessage(Find(FileDialogClass), Native.WM_COMMAND, 1 /* IDOK */, 0);

        WaitFor(() => Find(FileDialogClass) == IntPtr.Zero && (Dialog != IntPtr.Zero || IsLoaded(name)),
            TimeSpan.FromSeconds(15), $"'{name}' to load");
        Thread.Sleep(500);
        if (Dialog != IntPtr.Zero) ThrowForDialog($"Split Second would not open '{name}'");
        if (!IsLoaded(name)) throw new SplitSecondException($"Expected '{name}' to be loaded, but the title is '{Title}'.");
    }

    /// <summary>Competitor count for the current gender, from the main window's status bar.</summary>
    public int CompetitorCount
    {
        get
        {
            var bar = Native.Children(MainForm).First(c => Native.ClassName(c) == "TStatusBar");
            var text = Native.StatusBarText(bar, 1); // "Alpine, Slalom, Men - 25 Comps"
            var match = Regex.Match(text, @"(\d+) Comp");
            return match.Success ? int.Parse(match.Groups[1].Value)
                : throw new SplitSecondException($"Unexpected main status bar text: '{text}'");
        }
    }

    /// <summary>Opens Timing > Time > 1st Run, acknowledging the practice mode notice.</summary>
    public void OpenFirstRunTiming()
    {
        if (!Title.StartsWith(ScratchPrefix, StringComparison.Ordinal))
            throw new SplitSecondException($"Refusing to open timing: '{Title}' is not a harness race.");

        Command("Timing", "Time", "1st Run");
        WaitFor(() => Dialog != IntPtr.Zero || IsTimingOpen, TimeSpan.FromSeconds(10), "timing window");
        if (Dialog != IntPtr.Zero)
        {
            if (Native.Title(Dialog) != "Information") ThrowForDialog("Split Second would not open the timing window");
            AcknowledgeDialog();
            WaitFor(() => IsTimingOpen, TimeSpan.FromSeconds(10), "timing window after the practice mode notice");
        }
        Thread.Sleep(500);
        if (!Native.BringToFront(TimingForm))
            throw new SplitSecondException("Windows would not bring Split Second to the front. Is the desktop locked?");
    }

    /// <summary>Racers with a recorded time. Forerunners are not counted by Split Second.</summary>
    public int TimedCount
    {
        get
        {
            var form = TimingForm;
            if (form == IntPtr.Zero) throw new SplitSecondException("The timing window is not open.");
            var bar = Native.Children(form).First(c => Native.ClassName(c) == "TStatusBar");
            var text = Native.StatusBarText(bar, 0); // "Number with a time=0  DNS=25  DNF=0  DSQ=0"
            var match = Regex.Match(text, @"with a time=(\d+)");
            return match.Success ? int.Parse(match.Groups[1].Value)
                : throw new SplitSecondException($"Unexpected timing status bar text: '{text}'");
        }
    }

    /// <summary>
    /// Does the operator's job of keying in the bib at the start. Split Second offers FA, FB, FC, FD... and
    /// never moves on to the racers by itself, so this is needed before bib 1.
    /// </summary>
    public void KeyInStartBib(string bib)
    {
        var group = Native.Children(TimingForm).First(c => Native.ClassName(c) == "TGroupBox" && Native.Title(c) == "Start");
        var grid = Native.Children(group).First(c => Native.ClassName(c) == "TStringGrid");
        foreach (var ch in bib)
        {
            // The first character opens an in-place editor inside the grid; the rest go to that editor.
            var editor = Native.Children(grid).FirstOrDefault(Native.IsWindowVisible);
            Native.PostMessage(editor == IntPtr.Zero ? grid : editor, Native.WM_CHAR, ch, 0);
            Thread.Sleep(100);
        }
        var target = Native.Children(grid).FirstOrDefault(Native.IsWindowVisible);
        if (target == IntPtr.Zero) target = grid;
        Native.PostMessage(target, Native.WM_KEYDOWN, VK_RETURN, 0);
        Native.PostMessage(target, Native.WM_KEYUP, VK_RETURN, 0);
        Thread.Sleep(200);
        if (Dialog != IntPtr.Zero) ThrowForDialog($"Split Second would not put bib {bib} in the start");
    }

    public void CloseTiming()
    {
        for (var i = 0; i < 20 && (Dialog != IntPtr.Zero || TimingForm != IntPtr.Zero); i++)
        {
            if (Dialog != IntPtr.Zero) AcknowledgeDialog();
            else Native.PostMessage(TimingForm, Native.WM_CLOSE, 0, 0);
            Thread.Sleep(250);
        }
    }

    public string Screenshot(string label)
    {
        var window = new[] { Dialog, TimingForm, MainForm }.First(w => w != IntPtr.Zero);
        var path = Path.Combine(_artifactDir, $"{++_screenshots:00}-{label}.png");
        Native.Screenshot(window, path);
        return path;
    }

    public void WaitFor(Func<bool> condition, TimeSpan timeout, string what)
    {
        var clock = Stopwatch.StartNew();
        while (!condition())
        {
            if (_process.HasExited) throw new SplitSecondException($"Split Second exited while waiting for {what}.");
            if (clock.Elapsed > timeout) throw new SplitSecondException($"Timed out after {timeout.TotalSeconds:0}s waiting for {what}.");
            Thread.Sleep(100);
        }
    }

    public void Dispose()
    {
        if (!_process.HasExited)
        {
            CloseTiming();
            if (MainForm != IntPtr.Zero) Native.PostMessage(MainForm, Native.WM_CLOSE, 0, 0);
            // Only ever our own process (Launch refuses to share), and only scratch data is loaded.
            if (!_process.WaitForExit(10_000)) _process.Kill();
            _process.WaitForExit(5_000);
        }
        _process.Dispose();
    }

    private List<IntPtr> Windows() => Native.VisibleTopLevelWindows(_process.Id);

    private IntPtr Find(string className) => Windows().FirstOrDefault(w => Native.ClassName(w) == className);

    private bool IsLoaded(string fileName) => Title.StartsWith(fileName, StringComparison.OrdinalIgnoreCase);

    private void Command(params string[] menuPath)
    {
        var id = Native.FindMenuCommand(MainForm, menuPath);
        Native.PostMessage(MainForm, Native.WM_COMMAND, (IntPtr)id, 0);
    }

    private IntPtr FileNameEdit()
    {
        var dialog = Find(FileDialogClass);
        if (dialog == IntPtr.Zero) return IntPtr.Zero;
        var combo = Native.Children(dialog).FirstOrDefault(
            c => Native.ClassName(c) == "ComboBoxEx32" && Native.GetDlgCtrlID(c) == FileNameComboId);
        return combo == IntPtr.Zero ? IntPtr.Zero : Native.Children(combo).FirstOrDefault(c => Native.ClassName(c) == "Edit");
    }

    private void AcknowledgeDialog()
    {
        // "Yes" answers "There are still competitors on course. Close anyway?", which a failed run can leave behind.
        var button = Native.Children(Dialog).FirstOrDefault(c => Native.Title(c).Replace("&", "") is "OK" or "Yes");
        if (button == IntPtr.Zero) ThrowForDialog("Split Second is asking something the harness does not know how to answer");
        Native.PostMessage(button, Native.BM_CLICK, 0, 0);
        Thread.Sleep(500);
    }

    /// <summary>
    /// The message itself is painted rather than being a child window, so it cannot be read back.
    /// Save a screenshot and point at that instead.
    /// </summary>
    private void ThrowForDialog(string context)
    {
        var title = Native.Title(Dialog);
        var shot = Screenshot("dialog");
        var ok = Native.Children(Dialog).FirstOrDefault(c => Native.Title(c).Replace("&", "") == "OK");
        if (ok != IntPtr.Zero)
        {
            Native.PostMessage(ok, Native.BM_CLICK, 0, 0);
            Thread.Sleep(500);
        }
        throw new SplitSecondException($"{context}: it showed a '{title}' dialog. Screenshot: {shot}");
    }
}
