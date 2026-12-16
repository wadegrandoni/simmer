using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;

namespace Simmer.SplitSecond.Tests.Driver;

/// <summary>Win32 calls used to drive Split Second without needing keyboard focus.</summary>
internal static class Native
{
    public const uint WM_SETTEXT = 0x000C;
    public const uint WM_GETTEXT = 0x000D;
    public const uint WM_CLOSE = 0x0010;
    public const uint WM_KEYDOWN = 0x0100;
    public const uint WM_KEYUP = 0x0101;
    public const uint WM_CHAR = 0x0102;
    public const uint WM_COMMAND = 0x0111;
    public const uint BM_CLICK = 0x00F5;
    private const uint SB_GETTEXTW = 0x040D;
    private const uint MF_BYPOSITION = 0x0400;

    private delegate bool EnumProc(IntPtr hwnd, IntPtr lParam);

    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumProc proc, IntPtr lParam);
    [DllImport("user32.dll")] private static extern bool EnumChildWindows(IntPtr parent, EnumProc proc, IntPtr lParam);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowText(IntPtr hwnd, StringBuilder text, int max);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr hwnd, StringBuilder text, int max);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hwnd, out Rect rect);
    [DllImport("user32.dll")] private static extern bool PrintWindow(IntPtr hwnd, IntPtr hdc, uint flags);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr hwnd);
    [DllImport("user32.dll")] public static extern bool IsWindowEnabled(IntPtr hwnd);
    [DllImport("user32.dll")] public static extern int GetDlgCtrlID(IntPtr hwnd);
    [DllImport("user32.dll")] public static extern IntPtr GetMenu(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern IntPtr GetSubMenu(IntPtr menu, int index);
    [DllImport("user32.dll")] private static extern int GetMenuItemCount(IntPtr menu);
    [DllImport("user32.dll")] private static extern uint GetMenuItemID(IntPtr menu, int index);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetMenuString(IntPtr menu, uint index, StringBuilder text, int max, uint flags);
    [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr hwnd, uint msg, IntPtr w, IntPtr l);
    [DllImport("user32.dll", EntryPoint = "SendMessageW")] private static extern IntPtr SendMessage(IntPtr hwnd, uint msg, IntPtr w, IntPtr l);
    [DllImport("user32.dll", EntryPoint = "SendMessageW", CharSet = CharSet.Unicode)] public static extern IntPtr SendMessageText(IntPtr hwnd, uint msg, IntPtr w, string l);
    [DllImport("kernel32.dll")] private static extern IntPtr OpenProcess(uint access, bool inherit, uint pid);
    [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr handle);
    [DllImport("kernel32.dll")] private static extern IntPtr VirtualAllocEx(IntPtr process, IntPtr address, IntPtr size, uint type, uint protect);
    [DllImport("kernel32.dll")] private static extern bool VirtualFreeEx(IntPtr process, IntPtr address, IntPtr size, uint type);
    [DllImport("kernel32.dll")] private static extern bool ReadProcessMemory(IntPtr process, IntPtr address, byte[] buffer, IntPtr size, out IntPtr read);

    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern void mouse_event(uint flags, int dx, int dy, uint data, UIntPtr extra);

    /// <summary>
    /// Brings a window to the front. Windows refuses this from a background process such as a test runner
    /// unless that process supplied the latest input, so first send a mouse move of zero distance.
    /// </summary>
    public static bool BringToFront(IntPtr hwnd)
    {
        for (var i = 0; i < 10 && GetForegroundWindow() != hwnd; i++)
        {
            mouse_event(0x0001, 0, 0, 0, UIntPtr.Zero);
            SetForegroundWindow(hwnd);
            Thread.Sleep(100);
        }
        return GetForegroundWindow() == hwnd;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect { public int Left, Top, Right, Bottom; }

    public static string Title(IntPtr hwnd)
    {
        var sb = new StringBuilder(512);
        GetWindowText(hwnd, sb, sb.Capacity);
        return sb.ToString();
    }

    public static string ClassName(IntPtr hwnd)
    {
        var sb = new StringBuilder(256);
        GetClassName(hwnd, sb, sb.Capacity);
        return sb.ToString();
    }

    public static List<IntPtr> VisibleTopLevelWindows(int processId)
    {
        var result = new List<IntPtr>();
        EnumWindows((hwnd, _) =>
        {
            GetWindowThreadProcessId(hwnd, out var pid);
            if (pid == processId && IsWindowVisible(hwnd)) result.Add(hwnd);
            return true;
        }, IntPtr.Zero);
        return result;
    }

    public static List<IntPtr> Children(IntPtr parent)
    {
        var result = new List<IntPtr>();
        EnumChildWindows(parent, (hwnd, _) => { result.Add(hwnd); return true; }, IntPtr.Zero);
        return result;
    }

    /// <summary>Finds a menu command by its caption path, ignoring accelerators and shortcut text.</summary>
    public static uint FindMenuCommand(IntPtr window, params string[] path)
    {
        var menu = GetMenu(window);
        for (var depth = 0; depth < path.Length; depth++)
        {
            var index = -1;
            for (var i = 0; i < GetMenuItemCount(menu); i++)
            {
                // The Timing menu gains a "(Demo/Practice mode)" suffix when unlicensed, so match on prefix.
                if (MenuCaption(menu, i).StartsWith(path[depth], StringComparison.OrdinalIgnoreCase)) { index = i; break; }
            }
            if (index < 0) throw new SplitSecondException($"Menu '{string.Join(" > ", path)}' not found (no '{path[depth]}').");
            if (depth == path.Length - 1) return GetMenuItemID(menu, index);
            menu = GetSubMenu(menu, index);
        }
        throw new ArgumentException("Empty menu path", nameof(path));
    }

    /// <summary>Raw caption including any "\tShortcut" suffix, without accelerator ampersands.</summary>
    public static IEnumerable<string> MenuCaptions(IntPtr window, int topLevelIndex)
    {
        var menu = GetSubMenu(GetMenu(window), topLevelIndex);
        for (var i = 0; i < GetMenuItemCount(menu); i++) yield return MenuCaption(menu, i);
    }

    private static string MenuCaption(IntPtr menu, int index)
    {
        var sb = new StringBuilder(512);
        GetMenuString(menu, (uint)index, sb, sb.Capacity, MF_BYPOSITION);
        return sb.ToString().Replace("&", "");
    }

    /// <summary>Reads a status bar panel. The text buffer has to live in the target process.</summary>
    public static string StatusBarText(IntPtr statusBar, int panel)
    {
        const int size = 2048;
        GetWindowThreadProcessId(statusBar, out var pid);
        var process = OpenProcess(0x0008 | 0x0010 | 0x0020, false, pid); // VM_OPERATION | VM_READ | VM_WRITE
        if (process == IntPtr.Zero) throw new SplitSecondException("Could not open the Split Second process to read its status bar.");
        var remote = VirtualAllocEx(process, IntPtr.Zero, size, 0x3000, 0x04);
        try
        {
            SendMessage(statusBar, SB_GETTEXTW, panel, remote);
            var buffer = new byte[size];
            ReadProcessMemory(process, remote, buffer, size, out _);
            var text = Encoding.Unicode.GetString(buffer);
            var end = text.IndexOf('\0');
            return (end >= 0 ? text[..end] : text).Trim();
        }
        finally
        {
            VirtualFreeEx(process, remote, IntPtr.Zero, 0x8000);
            CloseHandle(process);
        }
    }

    public static void Screenshot(IntPtr hwnd, string path)
    {
        GetWindowRect(hwnd, out var r);
        using var bitmap = new Bitmap(Math.Max(1, r.Right - r.Left), Math.Max(1, r.Bottom - r.Top));
        using (var g = Graphics.FromImage(bitmap))
        {
            var hdc = g.GetHdc();
            PrintWindow(hwnd, hdc, 2);
            g.ReleaseHdc(hdc);
        }
        bitmap.Save(path);
    }
}
