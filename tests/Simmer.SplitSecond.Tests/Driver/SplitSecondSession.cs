using System.Text.RegularExpressions;
using Simmer.Core.NatFIS;

namespace Simmer.SplitSecond.Tests.Driver;

/// <summary>
/// One Split Second process shared by every test, plus protection for the user's own Split Second data:
/// settings are snapshotted and put back afterwards, and only files named with
/// <see cref="SplitSecondDriver.ScratchPrefix"/> are ever opened or deleted.
/// </summary>
public sealed class SplitSecondSession : IDisposable
{
    private static readonly string Root = Path.Combine(Path.GetTempPath(), "simmer-e2e");
    private static readonly string SnapshotDir = Path.Combine(Root, "settings-snapshot");
    private static readonly string Documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);

    // Split Second's data folder can be moved (recorded in the registry). Changing the defaults anywhere else
    // has no effect, so the timer stayed selected and the run used demo mode, and the real defaults were left
    // pointing at a scratch race afterwards.
    private static readonly string DataDir = Simmer.Core.Interop.SplitSecondSettings.DataFolder;

    // The defaults file also holds the recent files list and "last race", which Split Second reopens on launch.
    private static readonly string[] SettingsFiles =
    [
        Path.Combine(DataDir, Simmer.Core.Interop.SplitSecondSettings.DefaultsFileName),
        Path.Combine(Documents, "SplitSecondTimingLog.txt")
    ];

    private readonly string _runDir = Path.Combine(Root, DateTime.Now.ToString("yyyyMMdd-HHmmss"));
    private SplitSecondDriver? _driver;

    /// <summary>Started on first use, so a skipped run never launches anything.</summary>
    public SplitSecondDriver Driver
    {
        get
        {
            if (_driver != null) return _driver;
            if (System.Diagnostics.Process.GetProcessesByName(SplitSecondDriver.ProcessName).Length == 0)
            {
                RestoreSettings(); // left over if an earlier run was killed
                SnapshotSettings();
                ApplyTestSettings();
            }
            return _driver = SplitSecondDriver.Launch(_runDir);
        }
    }

    public string NewRacePath(string label)
    {
        Directory.CreateDirectory(_runDir);
        return Path.Combine(_runDir, $"{SplitSecondDriver.ScratchPrefix}{label}.NatFIS");
    }

    public void Dispose()
    {
        if (_driver == null) return;
        _driver.Dispose();
        RestoreSettings();

        var backups = Path.Combine(DataDir, "Backups");
        if (Directory.Exists(backups))
        {
            foreach (var file in Directory.GetFiles(backups, SplitSecondDriver.ScratchPrefix + "*")) File.Delete(file);
        }
    }

    private static void SnapshotSettings()
    {
        // Build under another name first: a half-written snapshot must never be restored.
        var building = SnapshotDir + ".tmp";
        if (Directory.Exists(building)) Directory.Delete(building, true);
        Directory.CreateDirectory(building);
        foreach (var file in SettingsFiles.Where(File.Exists)) File.Copy(file, Path.Combine(building, Path.GetFileName(file)));
        Directory.Move(building, SnapshotDir);
    }

    /// <summary>
    /// Adjusts Split Second's settings for the duration of the run:
    /// <list type="bullet">
    /// <item>Last race: reopened on launch, which would load (and back up) one of the user's own races.</item>
    /// <item>Timer: Split Second only accepts F11/F12 in "practice mode", which it enters when no timer is
    /// configured. With a timer selected, even a disconnected one, the keys do nothing.</item>
    /// </list>
    /// </summary>
    private void ApplyTestSettings()
    {
        if (!File.Exists(SettingsFiles[0])) return;
        var generator = new NatFISGenerator();
        var path = NewRacePath("startup");
        generator.SaveToFile(generator.GenerateRace("E2E", "SL", "Men", 1), path);

        var settings = File.ReadAllText(SettingsFiles[0]);
        settings = SetValue(settings, "CurrentRace", path);
        settings = SetValue(settings, "SerialLAN", "0"); // 0 = serial, whose port and type default to "none"
        settings = SetValue(settings, "USBTimerIndex", "0");
        File.WriteAllText(SettingsFiles[0], settings);
    }

    private static string SetValue(string settings, string element, string value) =>
        Regex.Replace(settings, $"(?<=<{element}>).*?(?=</{element}>)", _ => value);

    private static void RestoreSettings()
    {
        if (!Directory.Exists(SnapshotDir)) return;
        foreach (var file in SettingsFiles)
        {
            var saved = Path.Combine(SnapshotDir, Path.GetFileName(file));
            if (File.Exists(saved)) File.Copy(saved, file, overwrite: true);
        }
        Directory.Delete(SnapshotDir, true);
    }
}

[CollectionDefinition(Name)]
public sealed class SplitSecondCollection : ICollectionFixture<SplitSecondSession>
{
    public const string Name = "Split Second";
}

/// <summary>
/// A test that needs the real Split Second. Opt-in, because it takes keyboard focus while it runs.
/// </summary>
public sealed class SplitSecondFactAttribute : FactAttribute
{
    public const string OptInVariable = "SIMMER_SPLITSECOND_E2E";

    public SplitSecondFactAttribute()
    {
        if (Environment.GetEnvironmentVariable(OptInVariable) != "1")
            Skip = $"Drives the real Split Second and takes keyboard focus. Set {OptInVariable}=1 to run.";
        else if (!File.Exists(SplitSecondDriver.ExePath))
            Skip = $"Split Second not found at {SplitSecondDriver.ExePath} (override with SPLITSECOND_EXE).";
    }
}
