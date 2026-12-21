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
/// <remarks>
/// A low-level keyboard hook sees every key pressed anywhere in Windows, and Windows waits for the hook
/// before delivering each one. The hook therefore lives on its own thread that does nothing but pump
/// messages: on the UI thread, any moment the UI was busy would hold up the whole keyboard, including the
/// F11/F12 Simmer injects, which then reached Simmer instead of Split Second.
/// </remarks>
[SupportedOSPlatform("windows")]
public sealed class PttKeyboardHook : IPttStateProvider
{
    private const int WH_KEYBOARD_LL = 13;
    private const int WM_KEYDOWN = 0x0100;
    private const int WM_KEYUP = 0x0101;
    private const int WM_SYSKEYDOWN = 0x0104;
    private const int WM_SYSKEYUP = 0x0105;
    private const uint WM_QUIT = 0x0012;
    private const uint LLKHF_INJECTED = 0x10;

    private delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelKeyboardProc lpfn, IntPtr hMod, uint dwThreadId);

    [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnhookWindowsHookEx(IntPtr hhk);

    [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern IntPtr GetModuleHandle(string? lpModuleName);

    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int vKey);

    [DllImport("user32.dll")]
    private static extern int GetMessage(out MSG lpMsg, IntPtr hWnd, uint wMsgFilterMin, uint wMsgFilterMax);

    [DllImport("user32.dll")]
    private static extern bool PostThreadMessage(uint idThread, uint msg, IntPtr wParam, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential)]
    private struct MSG
    {
        public IntPtr hwnd;
        public uint message;
        public IntPtr wParam;
        public IntPtr lParam;
        public uint time;
        public int ptX;
        public int ptY;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct KBDLLHOOKSTRUCT
    {
        public uint vkCode;
        public uint scanCode;
        public uint flags;
        public uint time;
        public IntPtr dwExtraInfo;
    }

    private readonly object _lifecycleLock = new();
    private readonly IntPtr? _simmerWindowOverride;
    private IntPtr _hookId = IntPtr.Zero;
    private LowLevelKeyboardProc? _proc;
    private Thread? _hookThread;
    private uint _hookThreadId;
    private volatile PttKeyCode _pttKey = PttKeyCode.LeftControl;
    private volatile bool _isPttHeld;
    private IntPtr _previousWindow = IntPtr.Zero;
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
    /// <param name="simmerWindowHandle">Handle to the Simmer main window (optional: by default the process's
    /// main window is looked up each time it is needed, since the hook is created before that window exists).</param>
    public PttKeyboardHook(IntPtr? simmerWindowHandle = null)
    {
        _simmerWindowOverride = simmerWindowHandle;
    }

    private IntPtr SimmerWindow
    {
        get
        {
            if (_simmerWindowOverride is { } hwnd && hwnd != IntPtr.Zero) return hwnd;
            using var process = Process.GetCurrentProcess();
            return process.MainWindowHandle;
        }
    }

    /// <inheritdoc />
    public void SetPttKey(PttKeyCode key)
    {
        _pttKey = key;
    }

    /// <inheritdoc />
    public void Start()
    {
        lock (_lifecycleLock)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_hookThread != null)
                return;

            using var started = new ManualResetEventSlim();
            Exception? startError = null;

            var thread = new Thread(() =>
            {
                try
                {
                    _hookThreadId = GetCurrentThreadId();
                    _proc = HookCallback;
                    // For a low-level hook the module only has to be one loaded in this process.
                    _hookId = SetWindowsHookEx(WH_KEYBOARD_LL, _proc, GetModuleHandle(null), 0);
                    if (_hookId == IntPtr.Zero)
                    {
                        startError = new InvalidOperationException(
                            $"Failed to set keyboard hook. Error code: {Marshal.GetLastWin32Error()}");
                        return;
                    }
                }
                catch (Exception ex)
                {
                    startError = ex;
                    return;
                }
                finally
                {
                    started.Set();
                }

                try
                {
                    // Pump until Stop() posts WM_QUIT. Windows calls the hook from inside GetMessage.
                    while (GetMessage(out _, IntPtr.Zero, 0, 0) > 0)
                    {
                    }
                }
                finally
                {
                    UnhookWindowsHookEx(_hookId);
                    _hookId = IntPtr.Zero;
                }
            })
            {
                IsBackground = true, // never keeps Simmer running after its window closes
                Name = "PTT keyboard hook",
                Priority = ThreadPriority.AboveNormal
            };

            thread.Start();
            started.Wait();

            if (startError != null)
            {
                thread.Join();
                _proc = null;
                throw startError as InvalidOperationException
                      ?? new InvalidOperationException("Failed to set keyboard hook.", startError);
            }

            _hookThread = thread;

            // Start watchdog timer to detect stuck PTT state
            _watchdogTimer = new Timer(WatchdogCallback, null, 500, 500);
        }
    }

    /// <inheritdoc />
    public void Stop()
    {
        lock (_lifecycleLock)
        {
            _watchdogTimer?.Dispose();
            _watchdogTimer = null;

            if (_hookThread != null)
            {
                PostThreadMessage(_hookThreadId, WM_QUIT, IntPtr.Zero, IntPtr.Zero);
                if (!_hookThread.Join(TimeSpan.FromSeconds(2)))
                {
                    Debug.WriteLine("Warning: PTT hook thread did not stop in time.");
                }
                _hookThread = null;
                _hookThreadId = 0;
            }

            _proc = null;
            _isPttHeld = false;
        }
    }

    private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        // CRITICAL: This callback must return as fast as possible!
        // Windows holds up every key in the system until it does, and drops the hook if it is too slow.

        if (nCode >= 0)
        {
            var hookStruct = Marshal.PtrToStructure<KBDLLHOOKSTRUCT>(lParam);

            // Keys Simmer (or anything else) synthesizes are not the operator pressing the radio button.
            // Without this, the Ctrl of Simmer's own Ctrl+Alt+S save looked like PTT on Left Ctrl.
            var injected = (hookStruct.flags & LLKHF_INJECTED) != 0;
            var vkCode = (PttKeyCode)hookStruct.vkCode;
            var pttKey = _pttKey; // Read volatile once

            if (!injected && vkCode == pttKey)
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
            // Don't move focus in the middle of a keystroke being sent to Split Second.
            lock (WindowFocusManager.InputLock)
            {
                // Save current foreground window and bring Simmer to front
                var simmerWindow = SimmerWindow;
                _previousWindow = WindowFocusManager.GetCurrentForegroundWindow();
                if (simmerWindow != IntPtr.Zero && _previousWindow != simmerWindow)
                {
                    WindowFocusManager.BringToForeground(simmerWindow);
                }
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
            IntPtr restoredWindow;
            lock (WindowFocusManager.InputLock)
            {
                restoredWindow = _previousWindow;

                // Restore previous foreground window
                if (_previousWindow != IntPtr.Zero && _previousWindow != SimmerWindow)
                {
                    WindowFocusManager.BringToForeground(_previousWindow);
                }
                _previousWindow = IntPtr.Zero;
            }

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
