using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Simmer.Core.Interop;

namespace Simmer.Core.Parrot.Services;

/// <summary>
/// Windows implementation of PTT detection using a global keyboard hook.
/// Handles focus management: brings Simmer to foreground on PTT press,
/// restores previous window on PTT release.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class PttKeyboardHook : IPttStateProvider
{
    private const int WH_KEYBOARD_LL = 13;
    private const int WM_KEYDOWN = 0x0100;
    private const int WM_KEYUP = 0x0101;
    private const int WM_SYSKEYDOWN = 0x0104;
    private const int WM_SYSKEYUP = 0x0105;

    private delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelKeyboardProc lpfn, IntPtr hMod, uint dwThreadId);

    [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnhookWindowsHookEx(IntPtr hhk);

    [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern IntPtr GetModuleHandle(string lpModuleName);

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int vKey);

    [StructLayout(LayoutKind.Sequential)]
    private struct KBDLLHOOKSTRUCT
    {
        public uint vkCode;
        public uint scanCode;
        public uint flags;
        public uint time;
        public IntPtr dwExtraInfo;
    }

    private IntPtr _hookId = IntPtr.Zero;
    private LowLevelKeyboardProc? _proc;
    private volatile PttKeyCode _pttKey = PttKeyCode.LeftControl;
    private volatile bool _isPttHeld;
    private IntPtr _previousWindow = IntPtr.Zero;
    private readonly IntPtr _simmerWindow;
    private bool _disposed;
    private Timer? _watchdogTimer;

    /// <inheritdoc />
    public bool IsPttHeld => _isPttHeld;

    /// <inheritdoc />
    public PttKeyCode PttKey => _pttKey;

    /// <inheritdoc />
    public bool IsActive => _hookId != IntPtr.Zero;

    /// <inheritdoc />
    public event EventHandler<PttStateChangedEventArgs>? PttStateChanged;

    /// <inheritdoc />
    public event EventHandler<PttFocusRestoredEventArgs>? FocusRestored;

    /// <summary>
    /// Creates a new PTT keyboard hook.
    /// </summary>
    /// <param name="simmerWindowHandle">Handle to the Simmer main window (optional, will use current process main window if not specified).</param>
    public PttKeyboardHook(IntPtr? simmerWindowHandle = null)
    {
        _simmerWindow = simmerWindowHandle ?? Process.GetCurrentProcess().MainWindowHandle;
    }

    /// <inheritdoc />
    public void SetPttKey(PttKeyCode key)
    {
        _pttKey = key;
    }

    /// <inheritdoc />
    public void Start()
    {
        if (_hookId != IntPtr.Zero)
            return;

        _proc = HookCallback;
        using var curProcess = Process.GetCurrentProcess();
        using var curModule = curProcess.MainModule;

        if (curModule == null)
            throw new InvalidOperationException("Cannot get current process module");

        _hookId = SetWindowsHookEx(WH_KEYBOARD_LL, _proc, GetModuleHandle(curModule.ModuleName), 0);

        if (_hookId == IntPtr.Zero)
        {
            var error = Marshal.GetLastWin32Error();
            throw new InvalidOperationException($"Failed to set keyboard hook. Error code: {error}");
        }

        // Start watchdog timer to detect stuck PTT state
        _watchdogTimer = new Timer(WatchdogCallback, null, 500, 500);
    }

    /// <inheritdoc />
    public void Stop()
    {
        _watchdogTimer?.Dispose();
        _watchdogTimer = null;

        if (_hookId != IntPtr.Zero)
        {
            UnhookWindowsHookEx(_hookId);
            _hookId = IntPtr.Zero;
        }
        _proc = null;
        _isPttHeld = false;
    }

    private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        // CRITICAL: This callback must return as fast as possible!
        // Windows will kill the hook if it takes too long.

        if (nCode >= 0)
        {
            var hookStruct = Marshal.PtrToStructure<KBDLLHOOKSTRUCT>(lParam);
            var vkCode = (PttKeyCode)hookStruct.vkCode;
            var pttKey = _pttKey; // Read volatile once

            if (vkCode == pttKey)
            {
                var msgType = wParam.ToInt32();
                var isKeyDown = msgType == WM_KEYDOWN || msgType == WM_SYSKEYDOWN;
                var isKeyUp = msgType == WM_KEYUP || msgType == WM_SYSKEYUP;

                if (isKeyDown && !_isPttHeld)
                {
                    _isPttHeld = true;
                    // Fire event on thread pool to not block hook
                    ThreadPool.QueueUserWorkItem(_ => OnPttPressed());
                }
                else if (isKeyUp && _isPttHeld)
                {
                    _isPttHeld = false;
                    // Fire event on thread pool to not block hook
                    ThreadPool.QueueUserWorkItem(_ => OnPttReleased());
                }
            }
        }

        return CallNextHookEx(_hookId, nCode, wParam, lParam);
    }

    /// <summary>
    /// Called on thread pool when PTT is pressed.
    /// </summary>
    private void OnPttPressed()
    {
        try
        {
            // Save current foreground window and bring Simmer to front
            _previousWindow = WindowFocusManager.GetCurrentForegroundWindow();
            if (_simmerWindow != IntPtr.Zero && _previousWindow != _simmerWindow)
            {
                WindowFocusManager.BringToForeground(_simmerWindow);
            }

            PttStateChanged?.Invoke(this, new PttStateChangedEventArgs
            {
                IsPressed = true,
                Timestamp = DateTime.UtcNow
            });
        }
        catch
        {
            // Don't let exceptions escape from thread pool
        }
    }

    /// <summary>
    /// Called on thread pool when PTT is released.
    /// </summary>
    private void OnPttReleased()
    {
        try
        {
            var restoredWindow = _previousWindow;

            // Restore previous foreground window
            if (_previousWindow != IntPtr.Zero && _previousWindow != _simmerWindow)
            {
                WindowFocusManager.BringToForeground(_previousWindow);
            }
            _previousWindow = IntPtr.Zero;

            PttStateChanged?.Invoke(this, new PttStateChangedEventArgs
            {
                IsPressed = false,
                Timestamp = DateTime.UtcNow
            });

            // Notify listeners that focus has been restored
            FocusRestored?.Invoke(this, new PttFocusRestoredEventArgs
            {
                RestoredWindow = restoredWindow,
                Timestamp = DateTime.UtcNow
            });
        }
        catch
        {
            // Don't let exceptions escape from thread pool
        }
    }

    /// <summary>
    /// Watchdog timer callback - detects stuck PTT state when hook misses key release.
    /// </summary>
    private void WatchdogCallback(object? state)
    {
        if (_isPttHeld)
        {
            // Check if key is actually still pressed (high bit set = pressed)
            var keyState = GetAsyncKeyState((int)_pttKey);
            if ((keyState & 0x8000) == 0)
            {
                // Key is not pressed but _isPttHeld is true - hook missed the release
                _isPttHeld = false;
                ThreadPool.QueueUserWorkItem(_ => OnPttReleased());
            }
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_disposed)
            return;

        Stop();
        _disposed = true;
    }
}
