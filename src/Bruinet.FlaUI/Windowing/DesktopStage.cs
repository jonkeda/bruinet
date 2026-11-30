using System.Drawing;
using System.Runtime.InteropServices;
using Bruinet.Core.Recording;

namespace Bruinet.FlaUI.Windowing;

/// <summary>A visible top-level window of some process on the desktop.</summary>
/// <param name="Handle">The window's handle.</param>
/// <param name="ProcessId">The process it belongs to.</param>
/// <param name="Title">Its title; empty when it has none.</param>
public sealed record DesktopWindow(nint Handle, int ProcessId, string Title);

/// <summary>
/// The stage of a recording that shows the screen and not one window: the app maximized, whether it
/// is in front, the part of its monitor to record, and the windows of other apps that open on it (a
/// console, a browser). For an app the suite did not build, shown as a person sees it.
/// </summary>
/// <remarks>
/// <para>
/// A test run keeps its app out of the way and never needs this. A recording of a monitor records
/// whatever is on it, so the app has to be in front and nothing else should be in the picture.
/// </para>
/// <para>
/// Every member is one attempt about now (R2): a window that has not opened yet is not there, and the
/// suite waits with its own poll. The stage says whether the app is in front; it does not put it
/// there. This layer takes no foreground and sends no input (AD-005): an app is in front because it
/// was started shown, or because the suite's own stage brought it there.
/// </para>
/// </remarks>
public sealed class DesktopStage
{
    private const int ShowMaximized = 3;
    private const int ShowNormalNotActive = 4;
    private const int ExtendedFrameBounds = 9;
    private const int EffectiveDpi = 0;
    private const double UnscaledDpi = 96;
    private const uint MonitorDefaultToNearest = 2;
    private const uint WmClose = 0x0010;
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
    /// Gives the app's main window a fixed size, at the top-left corner of its monitor's work area, so a
    /// recording has the same picture on every machine: 1920 by 1080 for a full HD video. The size is
    /// the window as it is seen, in screen pixels; the unseen edge Windows keeps round a window for
    /// resizing is allowed for. A maximized window is restored first. Placing is not input (AD-005).
    /// </summary>
    /// <param name="size">The window's size as seen, in screen pixels.</param>
    /// <returns>The window's place on the screen now: record it with <see cref="Frame"/>.</returns>
    /// <exception cref="InvalidOperationException">The size does not fit the monitor's work area, or the window would not take it.</exception>
    public Rectangle Place(Size size)
    {
        var window = Window;
        return PhysicalPixels.Read(() =>
        {
            var work = WorkAreaOf(MonitorFromWindow(window, MonitorDefaultToNearest));
            if (size.Width > work.Width || size.Height > work.Height)
            {
                throw new InvalidOperationException(
                    $"A stage of {size.Width}x{size.Height} does not fit the monitor, whose work area is {work.Width}x{work.Height} pixels: "
                    + "record on a larger monitor or a virtual machine, or ask for a smaller stage.");
            }

            ShowWindow(window, ShowNormalNotActive);
            var wanted = new Rectangle(work.Location, size);
            MoveWindow(window, wanted);
            var seen = SeenFrame(window);
            if (seen != wanted && WholeWindow(window, out var whole))
            {
                // The window is larger than what is seen of it by its resize edge: ask for that much more.
                MoveWindow(window, Rectangle.FromLTRB(
                    wanted.Left - (seen.Left - whole.Left),
                    wanted.Top - (seen.Top - whole.Top),
                    wanted.Right + (whole.Right - seen.Right),
                    wanted.Bottom + (whole.Bottom - seen.Bottom)));
                seen = SeenFrame(window);
            }

            return seen.Size == size
                ? seen
                : throw new InvalidOperationException($"The window would not take {size.Width}x{size.Height}: it is {seen.Width}x{seen.Height}. An app may have a smallest or a fixed size of its own.");
        });
    }

    /// <summary>
    /// What to record after <see cref="Place"/>: the part of the monitor the app's main window covers, as it
    /// is seen. A menu or a dialog that falls outside it is cut off, so a window of another app that belongs
    /// in the picture is moved inside it (<see cref="MoveTo"/>).
    /// </summary>
    public RecordingTarget.Monitor Frame()
    {
        var window = Window;
        return new RecordingTarget.Monitor(MonitorFromWindow(window, MonitorDefaultToNearest), PhysicalPixels.Read(() => SeenFrame(window)));
    }

    /// <summary>
    /// The display scaling of the monitor the app is on: 1 at 100%, 1.25 at 125%. A video is the screen's
    /// pixels, so on a scaled monitor its text and controls are that much larger than a viewer expects.
    /// </summary>
    public double Scale
    {
        get
        {
            // Asked as a process that sees real pixels: one that does not is told 100% whatever the monitor.
            var monitor = MonitorFromWindow(Window, MonitorDefaultToNearest);
            return PhysicalPixels.Read(() => GetDpiForMonitor(monitor, EffectiveDpi, out var dpi, out _) == 0 && dpi > 0 ? dpi / UnscaledDpi : 1);
        }
    }

    /// <summary>Moves a window (of another app: a console, a browser) to a place on the screen, in screen pixels, without bringing it forward.</summary>
    /// <param name="window">The window.</param>
    /// <param name="bounds">Where it goes, and how large.</param>
    public static void MoveTo(DesktopWindow window, Rectangle bounds)
    {
        ArgumentNullException.ThrowIfNull(window);
        PhysicalPixels.Read(() =>
        {
            ShowWindow(window.Handle, ShowNormalNotActive);
            MoveWindow(window.Handle, bounds);
            return true;
        });
    }

    /// <summary>
    /// What to record: the monitor the app is on, without its taskbar, in screen pixels whatever this
    /// process's DPI awareness. Menus, dialogs and the windows of other apps on it are in the picture.
    /// </summary>
    /// <exception cref="InvalidOperationException">The monitor could not be read.</exception>
    public RecordingTarget.Monitor WorkArea()
    {
        var monitor = MonitorFromWindow(Window, MonitorDefaultToNearest);
        return new RecordingTarget.Monitor(monitor, PhysicalPixels.Read(() => WorkAreaOf(monitor)));
    }

    // Called with the thread reading physical pixels.
    private static Rectangle WorkAreaOf(nint monitor)
    {
        var info = new NativeMethods.MonitorInfo { Size = Marshal.SizeOf<NativeMethods.MonitorInfo>() };
        return NativeMethods.GetMonitorInfo(monitor, ref info)
            ? Rectangle.FromLTRB(info.WorkArea.Left, info.WorkArea.Top, info.WorkArea.Right, info.WorkArea.Bottom)
            : throw new InvalidOperationException("The monitor the app is on could not be read.");
    }

    // A window as it is seen: without the unseen edge Windows keeps round it. The whole window when the compositor does not say.
    private static Rectangle SeenFrame(nint window)
    {
        if (DwmGetWindowAttribute(window, ExtendedFrameBounds, out var frame, Marshal.SizeOf<NativeMethods.NativeRect>()) == 0)
        {
            return Rectangle.FromLTRB(frame.Left, frame.Top, frame.Right, frame.Bottom);
        }

        return WholeWindow(window, out var whole)
            ? whole
            : throw new InvalidOperationException("The app's window has gone, so its place is not known.");
    }

    private static bool WholeWindow(nint window, out Rectangle rectangle)
    {
        var read = GetWindowRect(window, out var native);
        rectangle = Rectangle.FromLTRB(native.Left, native.Top, native.Right, native.Bottom);
        return read;
    }

    private static void MoveWindow(nint window, Rectangle bounds)
        => NativeMethods.SetWindowPos(window, 0, bounds.X, bounds.Y, bounds.Width, bounds.Height, NativeMethods.SwpNoZOrder | NativeMethods.SwpNoActivate);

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
    private static extern bool GetWindowRect(nint window, out NativeMethods.NativeRect rect);

    [DllImport("dwmapi.dll")]
    private static extern int DwmGetWindowAttribute(nint window, int attribute, out NativeMethods.NativeRect value, int size);

    [DllImport("shcore.dll")]
    private static extern int GetDpiForMonitor(nint monitor, int type, out uint dpiX, out uint dpiY);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ShowWindow(nint window, int command);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PostMessage(nint window, uint message, nint w, nint l);
}
