using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;
using Simmer.Core.Interop;

namespace Simmer.Core.Timing;

[SupportedOSPlatform("windows")]
public class KeystrokeTimingProvider : ITimingProvider
{
    private const int VK_F11 = 0x7A;
    private const int VK_F12 = 0x7B;
    private const int VK_CONTROL = 0x11;
    private const int VK_MENU = 0x12; // Alt key
    private const int VK_S = 0x53;
    private const uint KEYEVENTF_EXTENDEDKEY = 0x0001;
    private const uint KEYEVENTF_KEYUP_EVENT = 0x0002;

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    private static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);

    [DllImport("user32.dll")]
    private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool EnumChildWindows(IntPtr hWndParent, EnumWindowsProc lpEnumFunc, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern void keybd_event(byte bVk, byte bScan, uint dwFlags, UIntPtr dwExtraInfo);

    private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

    private IntPtr _timingWindow = IntPtr.Zero;

    public bool SendStartPulse()
    {
        return SendKeyToWindow(VK_F11);
    }

    public bool SendFinishPulse()
    {
        return SendKeyToWindow(VK_F12);
    }

    /// <summary>
    /// Sends Ctrl+Alt+S to Split Second to force a file save.
    /// </summary>
    /// <returns>True if the keystroke was sent, false if the window was not found or focus failed.</returns>
    public bool SendSaveKeystroke()
    {
        var hwnd = FindTimingWindow();
        if (hwnd == IntPtr.Zero)
        {
            return false;
        }

        using var focusScope = new FocusScope(hwnd, maxRetries: 3);

        if (!focusScope.FocusAcquired)
        {
            Debug.WriteLine("Warning: Failed to focus Split Second for save keystroke.");
            return false;
        }

        // Press and release Ctrl+Alt+S using same pattern as F11/F12
        // Hold down modifiers
        keybd_event((byte)VK_CONTROL, 0, KEYEVENTF_EXTENDEDKEY, UIntPtr.Zero);
        keybd_event((byte)VK_MENU, 0, KEYEVENTF_EXTENDEDKEY, UIntPtr.Zero);
        Thread.Sleep(10);

        // Press and release S while modifiers held
        keybd_event((byte)VK_S, 0, KEYEVENTF_EXTENDEDKEY, UIntPtr.Zero);
        Thread.Sleep(10);
        keybd_event((byte)VK_S, 0, KEYEVENTF_EXTENDEDKEY | KEYEVENTF_KEYUP_EVENT, UIntPtr.Zero);
        Thread.Sleep(10);

        // Release modifiers
        keybd_event((byte)VK_MENU, 0, KEYEVENTF_EXTENDEDKEY | KEYEVENTF_KEYUP_EVENT, UIntPtr.Zero);
        keybd_event((byte)VK_CONTROL, 0, KEYEVENTF_EXTENDEDKEY | KEYEVENTF_KEYUP_EVENT, UIntPtr.Zero);

        return true;
    }

    private bool SendKeyToWindow(int virtualKeyCode)
    {
        var hwnd = FindTimingWindow();
        if (hwnd == IntPtr.Zero)
        {
            Debug.WriteLine("Warning: Split Second timing window not found. Pulse NOT sent.");
            return false;
        }

        // Use FocusScope for reliable focus management with automatic restoration
        using var focusScope = new FocusScope(hwnd, maxRetries: 3);

        if (!focusScope.FocusAcquired)
        {
            // DON'T send keystroke - it would go to wrong window
            Debug.WriteLine("Warning: Failed to focus Split Second after retries. Pulse NOT sent.");
            return false;
        }

        // Focus verified - safe to send exactly one keystroke
        keybd_event((byte)virtualKeyCode, 0, KEYEVENTF_EXTENDEDKEY, UIntPtr.Zero);
        Thread.Sleep(10);
        keybd_event((byte)virtualKeyCode, 0, KEYEVENTF_EXTENDEDKEY | KEYEVENTF_KEYUP_EVENT, UIntPtr.Zero);

        return true;
        // FocusScope.Dispose() auto-restores previous window
    }

    public async Task<bool> SendStartPulseAsync()
    {
        return await Task.Run(() => SendStartPulse());
    }

    public async Task<bool> SendFinishPulseAsync()
    {
        return await Task.Run(() => SendFinishPulse());
    }

    public bool IsTargetWindowAvailable()
    {
        return FindTimingWindow() != IntPtr.Zero;
    }

    public string? GetTargetWindowTitle()
    {
        var hwnd = FindTimingWindow();
        if (hwnd == IntPtr.Zero) return null;

        var sb = new StringBuilder(256);
        GetWindowText(hwnd, sb, sb.Capacity);
        return sb.ToString();
    }

    private IntPtr FindTimingWindow()
    {
        // Check if cached window is still valid
        if (_timingWindow != IntPtr.Zero && IsWindowVisible(_timingWindow))
        {
            if (HasTimingWindowControls(_timingWindow))
            {
                return _timingWindow;
            }
            _timingWindow = IntPtr.Zero;
        }

        // Find all Split Second windows and look for the timing window (has "On Course" child)
        var splitSecondWindows = new List<IntPtr>();

        EnumWindows((hwnd, lParam) =>
        {
            if (!IsWindowVisible(hwnd)) return true;

            var sb = new StringBuilder(256);
            GetWindowText(hwnd, sb, sb.Capacity);
            var title = sb.ToString();

            var isSplitSecond = title.Contains("Split Second", StringComparison.OrdinalIgnoreCase) ||
                title.Contains("FIS Scoring Software", StringComparison.OrdinalIgnoreCase);

            if (isSplitSecond)
            {
                splitSecondWindows.Add(hwnd);
            }
            return true; // Continue enumeration
        }, IntPtr.Zero);

        // Find the one with timing controls (the timing window)
        foreach (var hwnd in splitSecondWindows)
        {
            if (HasTimingWindowControls(hwnd))
            {
                _timingWindow = hwnd;
                return _timingWindow;
            }
        }

        return IntPtr.Zero;
    }

    private bool HasTimingWindowControls(IntPtr parentHwnd)
    {
        bool found = false;
        var searchTerms = new[] { "On Course", "Practice Start", "Practice Finish", "Finished", "Leaders" };

        EnumChildWindows(parentHwnd, (childHwnd, lParam) =>
        {
            var sb = new StringBuilder(256);
            GetWindowText(childHwnd, sb, sb.Capacity);
            var text = sb.ToString();

            foreach (var term in searchTerms)
            {
                if (text.Contains(term, StringComparison.OrdinalIgnoreCase))
                {
                    found = true;
                    return false; // Stop enumeration
                }
            }
            return true; // Continue enumeration
        }, IntPtr.Zero);

        return found;
    }

    /// <summary>
    /// Debug method to list all child window texts for a given parent window.
    /// </summary>
    public List<string> GetChildWindowTexts(IntPtr parentHwnd)
    {
        var texts = new List<string>();

        EnumChildWindows(parentHwnd, (childHwnd, lParam) =>
        {
            var sb = new StringBuilder(256);
            GetWindowText(childHwnd, sb, sb.Capacity);
            var text = sb.ToString();
            if (!string.IsNullOrWhiteSpace(text))
            {
                texts.Add(text);
            }
            return true;
        }, IntPtr.Zero);

        return texts;
    }

    /// <summary>
    /// Debug method to list all Split Second windows and their child texts.
    /// </summary>
    public Dictionary<string, List<string>> DebugListAllWindows()
    {
        var result = new Dictionary<string, List<string>>();

        EnumWindows((hwnd, lParam) =>
        {
            if (!IsWindowVisible(hwnd)) return true;

            var sb = new StringBuilder(256);
            GetWindowText(hwnd, sb, sb.Capacity);
            var title = sb.ToString();

            if (title.Contains("Split Second", StringComparison.OrdinalIgnoreCase) ||
                title.Contains("FIS Scoring Software", StringComparison.OrdinalIgnoreCase))
            {
                result[title + $" (0x{hwnd:X})"] = GetChildWindowTexts(hwnd);
            }
            return true;
        }, IntPtr.Zero);

        return result;
    }

    public bool FocusTimingWindow()
    {
        var hwnd = FindTimingWindow();
        if (hwnd == IntPtr.Zero)
        {
            Debug.WriteLine("Warning: Cannot focus Split Second - timing window not found.");
            return false;
        }

        return WindowFocusManager.BringToForegroundWithRetry(hwnd);
    }
}
