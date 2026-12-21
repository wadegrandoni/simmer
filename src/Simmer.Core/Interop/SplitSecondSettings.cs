using System.Text.RegularExpressions;

namespace Simmer.Core.Interop;

/// <summary>
/// Reads the parts of Split Second's own settings that decide whether it will accept Simmer's keystrokes.
/// </summary>
/// <remarks>
/// Split Second only acts on F11/F12 in practice mode, which it uses when no timer is configured in
/// Timing &gt; Setup and Test Timing. With a timer selected, even one that is not plugged in, it runs in demo
/// mode and ignores the keys, so a simulation appears to run while nothing is timed.
/// The settings live in "National FIS Defaults.NatFIS" in Split Second's data folder (see <see cref="DataFolder"/>):
/// SerialLAN is the connection type (0 serial, 1 LAN, 2 USB) and USBTimerIndex the USB timer (0 none).
/// </remarks>
public sealed record SplitSecondSettings(int? ConnectionType, int? UsbTimerIndex)
{
    public const string DefaultsFileName = "National FIS Defaults.NatFIS";

    /// <summary>
    /// Split Second's data folder, where it keeps its defaults. It can be moved (Split Second records the folder
    /// in the registry as "Data Folder"); otherwise it is "Documents\Split Second\National FIS".
    /// </summary>
    public static string DataFolder
    {
        get
        {
            if (OperatingSystem.IsWindows())
            {
                try
                {
                    using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Split Second\National FIS");
                    if (key?.GetValue("Data Folder") is string folder && !string.IsNullOrWhiteSpace(folder) &&
                        Directory.Exists(folder))
                    {
                        return folder;
                    }
                }
                catch (System.Security.SecurityException)
                {
                    // Fall back to the default location
                }
            }

            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                "Split Second", "National FIS");
        }
    }

    public static string DefaultPath => Path.Combine(DataFolder, DefaultsFileName);

    /// <summary>
    /// True when the settings show a LAN or USB timer, so F11/F12 will be ignored. A serial timer cannot be
    /// seen from this file, so serial is treated as practice mode.
    /// </summary>
    public bool TimerConfigured => ConnectionType is 1 or 2 || UsbTimerIndex is > 0;

    public string ConnectionDescription => ConnectionType switch
    {
        0 => "serial",
        1 => "LAN",
        2 => UsbTimerIndex is > 0 ? $"USB (timer {UsbTimerIndex})" : "USB",
        _ => "unknown"
    };

    /// <summary>The warning to show the user, or null when Split Second should accept F11/F12.</summary>
    /// <remarks>
    /// The practice mode labels in Split Second's timing window are drawn without windows of their own, so they
    /// cannot be read from outside; the saved settings are the only way to tell.
    /// </remarks>
    public string? PracticeModeWarning => TimerConfigured
        ? $"Split Second has a {ConnectionDescription} timer selected, so it ignores the F11/F12 pulses Simmer sends. " +
          "In Split Second choose Timing > Setup and Test, and on the Timer tab choose Serial with Serial Port set to none. " +
          "If you have just done that, close and reopen Split Second so that it saves the change."
        : null;

    /// <summary>Reads Split Second's saved settings and returns the warning to show, or null if there is none.</summary>
    public static string? CurrentWarning() => TryLoad()?.PracticeModeWarning;

    /// <summary>Reads the settings from Split Second's defaults file, or returns null if it cannot be read.</summary>
    public static SplitSecondSettings? TryLoad(string? path = null)
    {
        try
        {
            path ??= DefaultPath;
            if (!File.Exists(path)) return null;
            // Split Second may have the file open; share it.
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var reader = new StreamReader(stream);
            return Parse(reader.ReadToEnd());
        }
        catch (IOException)
        {
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>Parses the content of a defaults file. Split Second writes it line by line, not as strict XML.</summary>
    public static SplitSecondSettings Parse(string content) =>
        new(ReadInt(content, "SerialLAN"), ReadInt(content, "USBTimerIndex"));

    private static int? ReadInt(string content, string element)
    {
        var match = Regex.Match(content, $"<{element}>\\s*(-?\\d+)\\s*</{element}>");
        return match.Success && int.TryParse(match.Groups[1].Value, out var value) ? value : null;
    }
}
