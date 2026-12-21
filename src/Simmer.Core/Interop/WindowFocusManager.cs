using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace Simmer.Core.Interop;

/// <summary>
/// Provides reliable window focus management utilities for Windows.
/// Uses AttachThreadInput pattern to bypass Windows focus restrictions.
/// </summary>
[SupportedOSPlatform("windows")]
public static class WindowFocusManager
{
    private const int MaxRetries = 3;
    private const int RetryDelayMs = 20;
    private const int PostFocusDelayMs = 30;

    /// <summary>
    /// Held by everything in Simmer that moves keyboard focus or synthesizes keystrokes.
    /// Start pulses, finish pulses, the save keystroke and the PTT focus switch all run on different
    /// threads; without this they interleave (an F12 sent while Ctrl+Alt of a save are held arrives as
    /// Ctrl+Alt+F12, or focus is pulled back to Simmer between a focus change and its keystroke).
    /// </summary>
    public static readonly object InputLock = new();

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

    [DllImport("user32.dll")]
    private static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool fAttach);

    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    [DllImport("user32.dll")]
    private static extern bool BringWindowToTop(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool IsWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool IsIconic(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool IsHungAppWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern void mouse_event(uint dwFlags, int dx, int dy, uint dwData, UIntPtr dwExtraInfo);

    private const int SW_RESTORE = 9;
    private const uint MOUSEEVENTF_MOVE = 0x0001;

    /// <summary>
    /// Gets the handle of the current foreground window.
    /// </summary>
    public static IntPtr GetCurrentForegroundWindow() => GetForegroundWindow();

    /// <summary>
    /// Verifies that the specified window currently has focus.
    /// </summary>
    /// <param name="expectedHwnd">The window handle to verify.</param>
    /// <returns>True if the window has focus, false otherwise.</returns>
    public static bool VerifyFocus(IntPtr expectedHwnd)
    {
        return GetForegroundWindow() == expectedHwnd;
    }

    /// <summary>
    /// Attempts to bring a window to the foreground using AttachThreadInput pattern.
    /// </summary>
    /// <param name="hWnd">Handle of the window to bring to foreground.</param>
    /// <returns>True if the window now has focus, false otherwise.</returns>
    public static bool BringToForeground(IntPtr hWnd)
    {
        if (hWnd == IntPtr.Zero || !IsWindow(hWnd))
            return false;

        // If already focused, we're done
        if (GetForegroundWindow() == hWnd)
            return true;

        try
        {
            // Only restore if window is minimized - avoid affecting window state otherwise
            if (IsIconic(hWnd))
            {
                ShowWindow(hWnd, SW_RESTORE);
            }

            var currentThreadId = GetCurrentThreadId();
            var foregroundHwnd = GetForegroundWindow();
            var foregroundThreadId = foregroundHwnd == IntPtr.Zero ? 0 : GetWindowThreadProcessId(foregroundHwnd, out _);

            // Attaching to a hung thread's input queue blocks this thread too, so only attach to a live one.
            var canAttach = foregroundThreadId != 0
                && foregroundThreadId != currentThreadId
                && !IsHungAppWindow(foregroundHwnd);

            var attached = canAttach && AttachThreadInput(currentThreadId, foregroundThreadId, true);
            try
            {
                BringWindowToTop(hWnd);
                SetForegroundWindow(hWnd);
            }
            finally
            {
                if (attached)
                {
                    AttachThreadInput(currentThreadId, foregroundThreadId, false);
                }
            }

            if (GetForegroundWindow() != hWnd)
            {
                // Windows only lets the process that supplied the latest input change the foreground window.
                // A zero-distance mouse move makes Simmer that process without moving anything.
                mouse_event(MOUSEEVENTF_MOVE, 0, 0, 0, UIntPtr.Zero);
                SetForegroundWindow(hWnd);
            }

            // Small delay for focus to settle
            Thread.Sleep(PostFocusDelayMs);

            return GetForegroundWindow() == hWnd;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Attempts to bring a window to foreground with retry logic.
    /// </summary>
    /// <param name="hWnd">Handle of the window to bring to foreground.</param>
    /// <param name="maxRetries">Maximum number of retry attempts (default 3).</param>
    /// <returns>True if the window now has focus, false otherwise.</returns>
    public static bool BringToForegroundWithRetry(IntPtr hWnd, int maxRetries = MaxRetries)
    {
        for (int attempt = 0; attempt < maxRetries; attempt++)
        {
            if (BringToForeground(hWnd))
                return true;

            if (attempt < maxRetries - 1)
                Thread.Sleep(RetryDelayMs);
        }

        return false;
    }
}

/// <summary>
/// Manages focus acquisition and automatic restoration for a target window.
/// On construction, saves the current foreground window and attempts to focus the target.
/// On disposal, restores focus to the previously focused window.
/// </summary>
/// <remarks>Callers should hold <see cref="WindowFocusManager.InputLock"/> for the scope's lifetime.</remarks>
/// <example>
/// using var focusScope = new FocusScope(targetHwnd);
/// if (focusScope.FocusAcquired)
/// {
///     // Send keystrokes to target window
/// }
/// // Previous window automatically restored on dispose
/// </example>
[SupportedOSPlatform("windows")]
public sealed class FocusScope : IDisposable
{
    private readonly IntPtr _previousWindow;
    private readonly IntPtr _targetWindow;
    private bool _disposed;

    /// <summary>
    /// Gets whether focus was successfully acquired on the target window.
    /// </summary>
    public bool FocusAcquired { get; }

    /// <summary>
    /// Gets the handle of the window that had focus before this scope was created.
    /// </summary>
    public IntPtr PreviousWindow => _previousWindow;

    /// <summary>
    /// Creates a new FocusScope, saving the current foreground window and focusing the target.
    /// </summary>
    /// <param name="targetHwnd">The window to focus.</param>
    /// <param name="maxRetries">Maximum number of focus acquisition attempts.</param>
    public FocusScope(IntPtr targetHwnd, int maxRetries = 3)
    {
        _targetWindow = targetHwnd;
        _previousWindow = WindowFocusManager.GetCurrentForegroundWindow();
        FocusAcquired = WindowFocusManager.BringToForegroundWithRetry(targetHwnd, maxRetries);
    }

    /// <summary>
    /// Restores focus to the previous window.
    /// </summary>
    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;

        // Restore previous window focus (nothing to do if the target already had it)
        if (_previousWindow != IntPtr.Zero && _previousWindow != _targetWindow)
        {
            WindowFocusManager.BringToForeground(_previousWindow);
        }
    }
}
