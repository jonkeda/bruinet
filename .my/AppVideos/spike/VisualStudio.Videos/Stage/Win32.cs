using System.Runtime.InteropServices;
using System.Text;

namespace VisualStudio.Videos.Stage;

/// <summary>The few window calls the stage needs.</summary>
internal static class Win32
{
    private const int MinimumSide = 20;
    private const uint MonitorDefaultToPrimary = 1;
    private const int ShowMaximized = 3;
    private const uint WmClose = 0x0010;
    private const byte VkMenu = 0x12;
    private const uint KeyUp = 0x0002;

    private delegate bool EnumWindowsProc(nint window, nint parameter);

    [DllImport("user32.dll")]
    private static extern bool EnumWindows(EnumWindowsProc callback, nint parameter);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(nint window, out uint processId);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(nint window);

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(nint window, out Rect rect);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowText(nint window, StringBuilder text, int count);

    [DllImport("user32.dll")]
    private static extern nint MonitorFromWindow(nint window, uint flags);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(nint window, int command);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(nint window);

    [DllImport("user32.dll")]
    private static extern nint GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern bool PostMessage(nint window, uint message, nint w, nint l);

    [DllImport("user32.dll")]
    private static extern void keybd_event(byte key, byte scan, uint flags, nuint extra);

    /// <summary>Every visible top-level window on the desktop, front first: its handle, process and title.</summary>
    public static IReadOnlyList<(nint Handle, int ProcessId, string Title)> VisibleWindows()
    {
        var found = new List<(nint, int, string)>();
        EnumWindows(
            (window, _) =>
            {
                if (IsWindowVisible(window) && GetWindowRect(window, out var rect)
                    && rect.Right - rect.Left >= MinimumSide && rect.Bottom - rect.Top >= MinimumSide)
                {
                    GetWindowThreadProcessId(window, out var processId);
                    var title = new StringBuilder(256);
                    GetWindowText(window, title, title.Capacity);
                    found.Add((window, (int)processId, title.ToString()));
                }

                return true;
            },
            0);
        return found;
    }

    [DllImport("user32.dll")]
    private static extern nint SetThreadDpiAwarenessContext(nint context);

    [DllImport("user32.dll")]
    private static extern bool GetMonitorInfo(nint monitor, ref MonitorInfo info);

    /// <summary>The monitor without its taskbar, in physical pixels whatever this process's DPI awareness.</summary>
    public static System.Drawing.Rectangle WorkArea(nint monitor)
    {
        const nint PerMonitorAwareV2 = -4;
        var before = SetThreadDpiAwarenessContext(PerMonitorAwareV2);
        try
        {
            var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
            return GetMonitorInfo(monitor, ref info)
                ? System.Drawing.Rectangle.FromLTRB(info.Work.Left, info.Work.Top, info.Work.Right, info.Work.Bottom)
                : throw new InvalidOperationException("The monitor's work area could not be read.");
        }
        finally
        {
            if (before != 0)
            {
                SetThreadDpiAwarenessContext(before);
            }
        }
    }

    public static int ProcessOf(nint window)
        => GetWindowThreadProcessId(window, out var processId) != 0 ? (int)processId : throw new InvalidOperationException("The window has gone.");

    public static nint MonitorOf(nint window) => MonitorFromWindow(window, MonitorDefaultToPrimary);

    public static void Maximize(nint window) => ShowWindow(window, ShowMaximized);

    public static void Close(nint window) => PostMessage(window, WmClose, 0, 0);

    public static bool IsInFront(nint window) => GetForegroundWindow() == window;

    /// <summary>Asks Windows to put the window in front; an Alt tap first, or Windows refuses a process that is not in front itself.</summary>
    public static bool BringToFront(nint window)
    {
        keybd_event(VkMenu, 0, 0, 0);
        keybd_event(VkMenu, 0, KeyUp, 0);
        SetForegroundWindow(window);
        return IsInFront(window);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo
    {
        public int Size;
        public Rect Monitor;
        public Rect Work;
        public uint Flags;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }
}
