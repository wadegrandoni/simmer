using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;
using Simmer.Core.Interop;

namespace Simmer.Core.Timing;

[SupportedOSPlatform("windows")]
public class KeystrokeTimingProvider : ITimingProvider
{
    private const ushort VK_F11 = 0x7A;
    private const ushort VK_F12 = 0x7B;
    private const ushort VK_LCONTROL = 0xA2;
    private const ushort VK_LMENU = 0xA4; // Left Alt
    private const ushort VK_S = 0x53;

    private const uint INPUT_KEYBOARD = 1;
    private const uint KEYEVENTF_KEYUP = 0x0002;
    private const uint MAPVK_VK_TO_VSC = 0;
    private const uint WM_NULL = 0x0000;
    private const uint SMTO_ABORTIFHUNG = 0x0002;

    /// <summary>
    /// How long to keep the target focused after the last key-up. Focus must not move until Windows has
    /// routed the keys, otherwise they land in whichever window is focused when they are routed.
    /// </summary>
    private const int DeliveryDelayMs = 30;

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);

    [DllImport("user32.dll")]
    private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool EnumChildWindows(IntPtr hWndParent, EnumWindowsProc lpEnumFunc, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(IntPtr hWnd);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);

    [DllImport("user32.dll")]
    private static extern uint MapVirtualKey(uint uCode, uint uMapType);

    [DllImport("user32.dll")]
    private static extern IntPtr SendMessageTimeout(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam,
        uint fuFlags, uint uTimeout, out IntPtr lpdwResult);

    private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential)]
    private struct INPUT
    {
        public uint type;
        public InputUnion u;
    }

    // The union must be as large as its largest member (MOUSEINPUT) or SendInput rejects the size.
    [StructLayout(LayoutKind.Explicit)]
    private struct InputUnion
    {
        [FieldOffset(0)] public KEYBDINPUT ki;
        [FieldOffset(0)] public MOUSEINPUT mi;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct KEYBDINPUT
    {
        public ushort wVk;
        public ushort wScan;
        public uint dwFlags;
        public uint time;
        public IntPtr dwExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MOUSEINPUT
    {
        public int dx;
        public int dy;
        public uint mouseData;
        public uint dwFlags;
        public uint time;
        public IntPtr dwExtraInfo;
    }

    private IntPtr _timingWindow = IntPtr.Zero;
    private readonly object _windowLock = new();

    public bool SendStartPulse()
    {
        return SendKeysToTimingWindow("start pulse (F11)", VK_F11);
    }

    public bool SendFinishPulse()
    {
        return SendKeysToTimingWindow("finish pulse (F12)", VK_F12);
    }

    /// <summary>
    /// Sends Ctrl+Alt+S to Split Second to force a file save.
    /// </summary>
    /// <returns>True if the keystroke was sent, false if the window was not found or focus failed.</returns>
    public bool SendSaveKeystroke()
    {
        return SendKeysToTimingWindow("save (Ctrl+Alt+S)", VK_LCONTROL, VK_LMENU, VK_S);
    }

    /// <summary>
    /// Focuses the timing window, presses the keys in order, releases them in reverse order and gives focus
    /// back. Only one caller at a time, across every thread, may move focus or send keys.
    /// </summary>
    private bool SendKeysToTimingWindow(string description, params ushort[] keys)
    {
        lock (WindowFocusManager.InputLock)
        {
            var hwnd = FindTimingWindow();
            if (hwnd == IntPtr.Zero)
            {
                Debug.WriteLine($"Warning: Split Second timing window not found. {description} NOT sent.");
                return false;
            }

            using var focusScope = new FocusScope(hwnd, maxRetries: 3);

            if (!focusScope.FocusAcquired)
            {
                // DON'T send keystroke - it would go to wrong window
                Debug.WriteLine($"Warning: Failed to focus Split Second after retries. {description} NOT sent.");
                return false;
            }

            var inputs = new List<INPUT>(keys.Length * 2);
            foreach (var key in keys) inputs.Add(KeyInput(key, keyUp: false));
            for (var i = keys.Length - 1; i >= 0; i--) inputs.Add(KeyInput(keys[i], keyUp: true));

            var sent = SendInput((uint)inputs.Count, inputs.ToArray(), Marshal.SizeOf<INPUT>());
            if (sent != inputs.Count)
            {
                // Usually UIPI: Split Second is running as administrator and Simmer is not.
                Debug.WriteLine($"Warning: SendInput sent {sent}/{inputs.Count} events for {description} " +
                                $"(error {Marshal.GetLastWin32Error()}).");
                return false;
            }

            // Keep the target focused until Windows has routed the keys to it, then make sure its thread is
            // pumping messages, before FocusScope gives focus back.
            Thread.Sleep(DeliveryDelayMs);
            SendMessageTimeout(hwnd, WM_NULL, IntPtr.Zero, IntPtr.Zero, SMTO_ABORTIFHUNG, 200, out _);

            return true;
            // FocusScope.Dispose() restores the previous window, still inside the lock.
        }
    }

    private static INPUT KeyInput(ushort virtualKey, bool keyUp)
    {
        // Real scan codes, and no extended-key flag: F11, F12, S and the left modifiers are not extended keys.
        return new INPUT
        {
            type = INPUT_KEYBOARD,
            u = new InputUnion
            {
                ki = new KEYBDINPUT
                {
                    wVk = virtualKey,
                    wScan = (ushort)MapVirtualKey(virtualKey, MAPVK_VK_TO_VSC),
                    dwFlags = keyUp ? KEYEVENTF_KEYUP : 0
                }
            }
        };
    }

    public Task<bool> SendStartPulseAsync()
    {
        return Task.Run(SendStartPulse);
    }

    public Task<bool> SendFinishPulseAsync()
    {
        return Task.Run(SendFinishPulse);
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
        lock (_windowLock)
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

                var title = WindowText(hwnd);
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
    }

    private static string WindowText(IntPtr hwnd)
    {
        var sb = new StringBuilder(256);
        GetWindowText(hwnd, sb, sb.Capacity);
        return sb.ToString();
    }

    private static bool HasTimingWindowControls(IntPtr parentHwnd)
    {
        bool found = false;
        var searchTerms = new[] { "On Course", "Practice Start", "Practice Finish", "Finished", "Leaders" };

        EnumChildWindows(parentHwnd, (childHwnd, lParam) =>
        {
            var text = WindowText(childHwnd);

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
            var text = WindowText(childHwnd);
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

            var title = WindowText(hwnd);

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

        lock (WindowFocusManager.InputLock)
        {
            return WindowFocusManager.BringToForegroundWithRetry(hwnd);
        }
    }
}
