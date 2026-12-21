using System;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Threading;
using System.Windows;

namespace Simmer.UI.Wpf.Services;

/// <summary>
/// Keeps Simmer to one copy per user session. Two copies each send pulses to Split Second and fight over
/// keyboard focus, and a copy whose window has closed but whose process kept running (as older versions
/// could) still holds a global keyboard hook.
/// </summary>
[SupportedOSPlatform("windows")]
internal static class SingleInstance
{
    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    [DllImport("user32.dll")]
    private static extern bool IsIconic(IntPtr hWnd);

    private const int SW_RESTORE = 9;

    /// <summary>
    /// Takes the single-instance mutex. If another copy has it, brings that copy's window forward, or offers
    /// to end it if it has no window, and returns false when this copy should exit.
    /// </summary>
    public static bool TryAcquire(string name, out Mutex? mutex)
    {
        mutex = new Mutex(initiallyOwned: false, name);
        if (TryWait(mutex)) return true;

        var others = OtherSimmerProcesses();
        var withWindow = others.FirstOrDefault(p => p.MainWindowHandle != IntPtr.Zero);
        if (withWindow != null)
        {
            var hwnd = withWindow.MainWindowHandle;
            if (IsIconic(hwnd)) ShowWindow(hwnd, SW_RESTORE);
            SetForegroundWindow(hwnd);
            Dispose(others);
            mutex.Dispose();
            mutex = null;
            return false;
        }

        // Every other copy is windowless: it closed without exiting.
        var answer = MessageBox.Show(
            "Another copy of Simmer is still running in the background without a window " +
            "(it did not shut down properly). It can stop keystrokes from reaching Split Second.\n\n" +
            "End it and start Simmer?",
            "Simmer", MessageBoxButton.YesNo, MessageBoxImage.Warning);

        if (answer == MessageBoxResult.Yes)
        {
            foreach (var process in others)
            {
                try
                {
                    process.Kill();
                    process.WaitForExit(5000);
                }
                catch
                {
                    // Already gone, or not ours to end
                }
            }

            if (TryWait(mutex, TimeSpan.FromSeconds(5)))
            {
                Dispose(others);
                return true;
            }

            MessageBox.Show("The other copy of Simmer could not be ended. Restart Windows and try again.",
                "Simmer", MessageBoxButton.OK, MessageBoxImage.Error);
        }

        Dispose(others);
        mutex.Dispose();
        mutex = null;
        return false;
    }

    private static bool TryWait(Mutex mutex, TimeSpan? timeout = null)
    {
        try
        {
            return mutex.WaitOne(timeout ?? TimeSpan.Zero);
        }
        catch (AbandonedMutexException)
        {
            // The previous owner was killed; the mutex is now ours.
            return true;
        }
    }

    private static Process[] OtherSimmerProcesses()
    {
        using var current = Process.GetCurrentProcess();
        return Process.GetProcessesByName(current.ProcessName)
            .Where(p =>
            {
                if (p.Id == current.Id) return false;
                try { return p.SessionId == current.SessionId; }
                catch { return false; }
            })
            .ToArray();
    }

    private static void Dispose(Process[] processes)
    {
        foreach (var process in processes) process.Dispose();
    }
}
