using System.Drawing;
using System.Runtime.InteropServices;
using Bruinet.Core.Diagnostics;
using Bruinet.Core.Recording;

namespace Bruinet.FlaUI.Windowing;

/// <summary>A visible top-level window of some process on the desktop.</summary>
/// <param name="Handle">The window's handle.</param>
/// <param name="ProcessId">The process it belongs to.</param>
/// <param name="Title">Its title; empty when it has none.</param>
public sealed record DesktopWindow(nint Handle, int ProcessId, string Title);

/// <summary>
/// The stage of a recording that shows the screen and not one window: the app in front and maximized,
/// the part of its monitor to record, and the windows of other apps that open on it (a console, a
/// browser). For an app the suite did not build, shown as a person sees it.
/// </summary>
/// <remarks>
/// <para>
/// A test run keeps its app out of the way and never needs this. A recording of a monitor records
/// whatever is on it, so the app has to be in front and nothing else should be in the picture.
/// </para>
/// <para>
/// Every member is one attempt about now (R2): a window that has not opened yet is not there, and the
/// suite waits with its own poll. Bringing the app to the front may tap the Alt key once, the only way
/// Windows lets a process that is not in front change which window is; that tap goes through
/// <see cref="PhysicalInput"/> (AD-005) and is refused when physical input is.
/// </para>
/// </remarks>
public sealed class DesktopStage
{
    private const int ShowMaximized = 3;
    private const uint MonitorDefaultToNearest = 2;
    private const uint WmClose = 0x0010;
    private const byte VkMenu = 0x12;
    private const uint KeyUp = 0x0002;
    private const int TitleLength = 512;

    private readonly Func<nint> _window;

    /// <summary>A stage for the app whose main window <paramref name="window"/> reads, each time it is asked.</summary>
    /// <param name="window">Reads the app's main window as it is now: an app may replace it.</param>
    public DesktopStage(Func<nint> window) => _window = window ?? throw new ArgumentNullException(nameof(window));

    /// <summary>A stage for the app whose main window's handle a driver gives as text (<c>CurrentWindowHandle</c>).</summary>
    /// <param name="handle">Reads the handle, each time it is asked.</param>
    public static DesktopStage ForWindow(Func<string> handle)
    {
        ArgumentNullException.ThrowIfNull(handle);
        return new DesktopStage(() => nint.Parse(handle(), System.Globalization.CultureInfo.InvariantCulture));
    }

    /// <summary>The app's main window, as it is now.</summary>
    public nint Window => _window();

    /// <summary>The process the app's main window belongs to.</summary>
    /// <exception cref="InvalidOperationException">The window has gone.</exception>
    public int ProcessId
        => NativeMethods.GetWindowThreadProcessId(Window, out var processId) != 0
            ? processId
            : throw new InvalidOperationException("The app's window has gone, so its process is not known.");

    /// <summary>Whether the app's main window is the one in front.</summary>
    public bool IsInFront => NativeMethods.GetForegroundWindow() == Window;

    /// <summary>Maximizes the app's main window on the monitor it is on.</summary>
    public void Maximize() => ShowWindow(Window, ShowMaximized);

    /// <summary>
    /// Puts the app's main window in front. Asked plainly first; when Windows refuses (it does, for a
    /// process that is not in front itself), once more after a tap of the Alt key.
    /// </summary>
    /// <returns>Whether the window is in front now.</returns>
    /// <exception cref="PhysicalInputRefusedException">The Alt tap was needed and physical input is refused.</exception>
    public bool BringToFront()
    {
        var window = Window;
        NativeMethods.SetForegroundWindow(window);
        if (NativeMethods.GetForegroundWindow() == window)
        {
            return true;
        }

        PhysicalInput.Used($"{nameof(DesktopStage)}.{nameof(BringToFront)}(Alt)", "an app that is in front already when the recording starts");
        keybd_event(VkMenu, 0, 0, 0);
        keybd_event(VkMenu, 0, KeyUp, 0);
        NativeMethods.SetForegroundWindow(window);
        return NativeMethods.GetForegroundWindow() == window;
    }

    /// <summary>
    /// What to record: the monitor the app is on, without its taskbar, in screen pixels whatever this
    /// process's DPI awareness. Menus, dialogs and the windows of other apps on it are in the picture.
    /// </summary>
    /// <exception cref="InvalidOperationException">The monitor could not be read.</exception>
    public RecordingTarget.Monitor WorkArea()
    {
        var monitor = MonitorFromWindow(Window, MonitorDefaultToNearest);
        var area = PhysicalPixels.Read(() =>
        {
            var info = new NativeMethods.MonitorInfo { Size = Marshal.SizeOf<NativeMethods.MonitorInfo>() };
            return NativeMethods.GetMonitorInfo(monitor, ref info)
                ? Rectangle.FromLTRB(info.WorkArea.Left, info.WorkArea.Top, info.WorkArea.Right, info.WorkArea.Bottom)
                : throw new InvalidOperationException("The monitor the app is on could not be read.");
        });
        return new RecordingTarget.Monitor(monitor, area);
    }

    /// <summary>Every visible top-level window on the desktop now, front first.</summary>
    public static IReadOnlyList<DesktopWindow> Windows()
    {
        var found = new List<DesktopWindow>();
        var title = new char[TitleLength];
        EnumWindows(
            (window, _) =>
            {
                if (IsWindowVisible(window) && NativeMethods.GetWindowThreadProcessId(window, out var processId) != 0)
                {
                    var length = GetWindowText(window, title, title.Length);
                    found.Add(new DesktopWindow(window, processId, length > 0 ? new string(title, 0, length) : string.Empty));
                }

                return true;
            },
            0);
        return found;
    }

    /// <summary>
    /// The visible windows of other processes now, front first: where a console, a browser or a viewer
    /// the app started shows up. The app's own windows are its driver's to search.
    /// </summary>
    public IReadOnlyList<DesktopWindow> WindowsOfOtherApps()
    {
        var own = ProcessId;
        return [.. Windows().Where(window => window.ProcessId != own)];
    }

    /// <summary>Asks a window to close, as its close button does; it may ask the person first, or refuse.</summary>
    /// <param name="window">The window.</param>
    public static void Close(DesktopWindow window)
    {
        ArgumentNullException.ThrowIfNull(window);
        PostMessage(window.Handle, WmClose, 0, 0);
    }

    private delegate bool EnumWindowsProc(nint window, nint parameter);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumWindows(EnumWindowsProc callback, nint parameter);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindowVisible(nint window);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowText(nint window, [Out] char[] text, int count);

    [DllImport("user32.dll")]
    private static extern nint MonitorFromWindow(nint window, uint flags);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ShowWindow(nint window, int command);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PostMessage(nint window, uint message, nint w, nint l);

    [DllImport("user32.dll")]
    private static extern void keybd_event(byte key, byte scan, uint flags, nuint extra);
}
