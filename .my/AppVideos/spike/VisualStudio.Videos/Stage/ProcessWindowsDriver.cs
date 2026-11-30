using System.Diagnostics;

namespace VisualStudio.Videos.Stage;

/// <summary>
/// A WPF driver over every top-level window of one process, front first: the main window, a modal
/// dialog, an open menu. Bruinet.Wpf's own driver holds one window for good; an IDE is many, and its
/// first (the start window) is not the one it ends on. Each window is a Bruinet.Wpf context attached
/// by its handle, so every element is Bruinet's own and nothing internal is used.
/// </summary>
public sealed class ProcessWindowsDriver(Process process) : IWpfDriver, IRecordable
{
    private readonly Dictionary<nint, WpfTestContext> _windows = [];
    private readonly Lock _gate = new();

    public Process Process { get; } = process;

    public bool HasExited => Process.HasExited;

    public IWpfElement Window => Front().Driver.Window;

    public string CurrentWindowHandle => Front().Driver.CurrentWindowHandle;

    /// <summary>The handle of the process's window in front; zero when it shows none.</summary>
    public nint FrontHandle => Handles().FirstOrDefault();

    /// <summary>
    /// The monitor the app is on, without the taskbar: a window's own frames leave out its menus and
    /// dialogs, and the taskbar shows what else the machine has open. A cropped monitor is recorded by
    /// ffmpeg's screen region, the last resort (Windows.Graphics.Capture takes a whole monitor only).
    /// </summary>
    public RecordingTarget? RecordingTarget
    {
        get
        {
            if (HasExited)
            {
                return null;
            }

            var monitor = Win32.MonitorOf(FrontHandle);
            return new RecordingTarget.Monitor(monitor, Win32.WorkArea(monitor));
        }
    }

    public IReadOnlyList<IWpfElement> FindElements(Locator locator)
    {
        var found = new List<IWpfElement>();
        foreach (var window in Windows())
        {
            try
            {
                found.AddRange(window.Driver.FindElements(locator));
            }
            catch (Exception exception) when (exception is not OutOfMemoryException)
            {
                // A window that closed while it was searched (a menu, a tooltip): the next attempt has the windows as they are then.
            }
        }

        return found;
    }

    public IReadOnlyList<IWpfElement> TopLevelWindows() => [.. Windows().Select(window => window.Driver.Window)];

    public void Close() => Front().Driver.Close();

    public void Quit()
    {
        if (!Process.HasExited)
        {
            Process.Kill(entireProcessTree: true);
        }
    }

    public byte[] TakeScreenshot() => Front().Driver.TakeScreenshot();

    public string GetPageSource() => GetAutomationTree();

    public string GetAutomationTree() => string.Join(Environment.NewLine, Windows().Select(window => window.Driver.GetAutomationTree()));

    public void Dispose()
    {
        lock (_gate)
        {
            foreach (var window in _windows.Values)
            {
                window.Dispose();
            }

            _windows.Clear();
        }
    }

    private WpfTestContext Front()
        => Windows().FirstOrDefault() ?? throw new InvalidOperationException($"'{Process.ProcessName}' shows no window.");

    private List<nint> Handles()
        => [.. Win32.VisibleWindows().Where(window => window.ProcessId == Process.Id).Select(window => window.Handle)];

    private List<WpfTestContext> Windows()
    {
        lock (_gate)
        {
            var handles = Handles();
            foreach (var gone in _windows.Keys.Where(handle => !handles.Contains(handle)).ToList())
            {
                _windows[gone].Dispose();
                _windows.Remove(gone);
            }

            var windows = new List<WpfTestContext>();
            foreach (var handle in handles)
            {
                if (!_windows.TryGetValue(handle, out var window))
                {
                    try
                    {
                        window = new WpfTestContext(new WpfTestContextOptions { WindowHandle = handle });
                        _windows[handle] = window;
                    }
                    catch (Exception exception) when (exception is not OutOfMemoryException)
                    {
                        // Gone before UI Automation resolved it.
                        continue;
                    }
                }

                windows.Add(window);
            }

            return windows;
        }
    }
}
