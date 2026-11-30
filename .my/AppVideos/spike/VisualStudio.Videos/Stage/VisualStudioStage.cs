using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using Bruinet.FlaUI.Windowing;

namespace VisualStudio.Videos.Stage;

/// <summary>
/// The stage: a Visual Studio of its own (a root suffix, so a developer's instances and settings are
/// untouched), in front, maximized, with nothing open; and the folder its projects go in. Bruinet.Wpf
/// starts it (with a clean environment) and follows it from its start window to its main window;
/// Bruinet.FlaUI's DesktopStage puts it in front and finds the console. What is left here is Visual
/// Studio's own: its start window, its automation, its projects.
/// </summary>
public static class VisualStudioStage
{
    public const string RootSuffix = "BruinetVideo";

    /// <summary>The picture: full HD, whatever the monitor.</summary>
    public static readonly System.Drawing.Size StageSize = new(1920, 1080);

    private static readonly TimeSpan StartTimeout = TimeSpan.FromMinutes(3);
    private static readonly TimeSpan Poll = TimeSpan.FromMilliseconds(250);
    private static readonly List<DesktopWindow> Consoles = [];
    private static DesktopStage? _stage;

    public static string Root { get; } = FindRoot();

    public static string Results { get; } = Path.Combine(Root, "TestResults", "appvideos");

    /// <summary>Where the video's projects are created; emptied at each start.</summary>
    public static string ProjectsFolder { get; } = Path.Combine(Results, "projects");

    public static string NotesPath { get; } = Path.Combine(Results, "spike-notes.log");

    /// <summary>What the run found out, a line each: the spike's raw findings.</summary>
    public static void Note(string line)
    {
        Directory.CreateDirectory(Results);
        File.AppendAllText(NotesPath, $"{DateTime.Now:HH:mm:ss.fff} {line}{Environment.NewLine}");
    }

    /// <summary>Empties the notes and the projects folder: before Visual Studio starts.</summary>
    public static void Reset()
    {
        Directory.CreateDirectory(Results);
        File.WriteAllText(NotesPath, string.Empty);
        if (Directory.Exists(ProjectsFolder))
        {
            Directory.Delete(ProjectsFolder, recursive: true);
        }

        Directory.CreateDirectory(ProjectsFolder);
    }

    /// <summary>
    /// From the start window to the main window, maximized, in front and tidy. The context was
    /// attached to the start window; Bruinet.FlaUI follows the app to the window that replaces it.
    /// </summary>
    public static void Prepare(IWpfTestContext context, DesktopStage stage)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(stage);
        _stage = stage;
        var clock = Stopwatch.StartNew();
        var skip = Locator.ByAutomationId("button_Skip");
        var menu = Locator.ByAutomationId("MenuBar");
        Until(() => context.TryFindElement(skip) is not null || context.TryFindElement(menu) is not null, "Visual Studio's first window");
        var first = stage.Window;
        if (context.TryFindElement(menu) is null)
        {
            // "Continue without code" closes the start window and opens the main one.
            context.FindElement(skip).Click();
            Until(() => TryFind(context, menu), "Visual Studio's main window");
        }

        Note($"main window after {clock.Elapsed.TotalSeconds:N1} s; the start window was {first}, the main window is {stage.Window}");
        var frame = stage.Place(StageSize);
        Note($"stage {frame.Width}x{frame.Height} at {frame.X},{frame.Y}; the monitor is at {stage.Scale:P0} scaling");
        Note(BringToFront(stage) ? "in front: yes" : "in front: NO - Windows refused; the monitor recording shows whatever is in front");
        Tidy(stage.ProcessId);
    }

    // Puts Visual Studio in front: asked plainly, then once more after an Alt tap, the one way Windows
    // lets a process that is not in front change which window is. The suite's own doing: Bruinet's
    // Windows layer takes no foreground and sends no input (AD-005).
    /// <summary>Puts Visual Studio in front again when another window took its place: before real keys are sent.</summary>
    public static void EnsureInFront()
    {
        if (_stage is { IsInFront: false } stage)
        {
            Note(BringToFront(stage) ? "brought to the front again before a shortcut" : "NOT in front before a shortcut: Windows refused");
        }
    }

    private static bool BringToFront(DesktopStage stage)
    {
        const byte alt = 0x12;
        const uint keyUp = 0x0002;
        SetForegroundWindow(stage.Window);
        if (!stage.IsInFront)
        {
            keybd_event(alt, 0, 0, 0);
            keybd_event(alt, 0, keyUp, 0);
            SetForegroundWindow(stage.Window);
        }

        return stage.IsInFront;
    }

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(nint window);

    [DllImport("user32.dll")]
    private static extern void keybd_event(byte key, byte scan, uint flags, nuint extra);

    // While the app goes from one window to the next, a read may find neither.
    private static bool TryFind(IWpfTestContext context, Locator locator)
    {
        try
        {
            return context.TryFindElement(locator) is not null;
        }
        catch (Exception between) when (between is Bruinet.Core.Exceptions.StaleElementException or InvalidOperationException)
        {
            return false;
        }
    }

    public static void Stop()
    {
        foreach (var console in Consoles)
        {
            DesktopStage.Close(console);
        }

        Consoles.Clear();
    }

    /// <summary>
    /// Waits for the debug console (a window of another process) and for <paramref name="text"/> in
    /// it. The window is the fact asserted; whether its text can be read is noted, not required.
    /// </summary>
    public static void WaitForConsole(string text, TimeSpan timeout)
    {
        var clock = Stopwatch.StartNew();
        var stage = _stage ?? throw new InvalidOperationException("The stage is not prepared.");
        DesktopWindow? found = null;
        Until(
            () => (found = stage.WindowsOfOtherApps().FirstOrDefault(window =>
                window.Title.Contains("Debug Console", StringComparison.OrdinalIgnoreCase) || window.Title.Contains("HelloVideo.exe", StringComparison.OrdinalIgnoreCase))) is not null,
            "the console window",
            timeout);
        var console = found!;
        Consoles.Add(console);

        // Inside the picture, over the lower part of the editor: Windows opens it wherever it likes.
        if (stage.Frame().Crop is { } picture)
        {
            DesktopStage.MoveTo(console, new System.Drawing.Rectangle(picture.X + 260, picture.Y + 330, 1100, 520));
        }
        foreach (var other in stage.WindowsOfOtherApps().Where(window => IsTerminal(window.ProcessId)))
        {
            Note($"terminal window on screen: '{other.Title}' ({Process.GetProcessById(other.ProcessId).ProcessName})");
        }

        Note($"console window '{console.Title}' of process {Process.GetProcessById(console.ProcessId).ProcessName} after {clock.Elapsed.TotalSeconds:N1} s");

        try
        {
            using var window = new WpfTestContext(new WpfTestContextOptions { WindowHandle = console.Handle });
            var read = false;
            for (var attempt = 0; attempt < 40 && !read; attempt++)
            {
                read = window.Driver.GetAutomationTree().Contains(text, StringComparison.Ordinal);
                if (!read)
                {
                    Thread.Sleep(Poll);
                }
            }

            Note(read ? $"console text read through UI Automation: '{text}' found" : $"console text NOT readable through UI Automation: '{text}' not in its tree");
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            Note($"console window not attachable: {exception.GetType().Name}: {exception.Message}");
        }
    }

    private static bool IsTerminal(int processId)
    {
        try
        {
            return Process.GetProcessById(processId).ProcessName is "WindowsTerminal" or "conhost" or "OpenConsole" or "VsDebugConsole" or "cmd";
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    public static string Devenv()
    {
        var vswhere = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Microsoft Visual Studio", "Installer", "vswhere.exe");
        using var process = Process.Start(new ProcessStartInfo(vswhere, "-prerelease -latest -property productPath") { UseShellExecute = false, RedirectStandardOutput = true })!;
        var path = process.StandardOutput.ReadToEnd().Trim();
        process.WaitForExit();
        return path.Length > 0 ? path : throw new InvalidOperationException("No Visual Studio found (vswhere).");
    }

    // Closes what a fresh instance opens by itself, through Visual Studio's automation (DTE): a video
    // starts on an empty IDE. What it could not close is noted.
    private static void Tidy(int processId)
    {
        try
        {
            dynamic? dte = null;
            Until(() => (dte = Rot.Find(processId)) is not null, "Visual Studio's automation object", TimeSpan.FromSeconds(30));
            var closed = new List<string>();
            foreach (dynamic window in dte!.Windows)
            {
                string caption = window.Caption;
                if (caption is "Chat" or "What's new" or "GitHub Copilot Chat" && (bool)window.Visible)
                {
                    window.Close();
                    closed.Add(caption);
                }
            }

            Note($"tidied through DTE: closed [{string.Join(", ", closed)}]");
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            Note($"tidy through DTE failed: {exception.GetType().Name}: {exception.Message}");
        }
    }

    private static void Until(Func<bool> condition, string what, TimeSpan? timeout = null)
    {
        var clock = Stopwatch.StartNew();
        while (!condition())
        {
            if (clock.Elapsed > (timeout ?? StartTimeout))
            {
                throw new TimeoutException($"Waited {(timeout ?? StartTimeout).TotalSeconds:N0} s for {what}.");
            }

            Thread.Sleep(Poll);
        }
    }

    private static string FindRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Bruinet.sln")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException("No Bruinet.sln above the output.");
    }

    // Visual Studio registers its DTE in the Running Object Table as "!VisualStudio.DTE.<version>:<pid>"
    // (as tests/Bruinet.Bdd.VisualStudio.UITests finds it).
    private static class Rot
    {
        [DllImport("ole32.dll")]
        private static extern int GetRunningObjectTable(int reserved, out IRunningObjectTable table);

        [DllImport("ole32.dll")]
        private static extern int CreateBindCtx(int reserved, out IBindCtx context);

        public static object? Find(int processId)
        {
            Marshal.ThrowExceptionForHR(GetRunningObjectTable(0, out var table));
            Marshal.ThrowExceptionForHR(CreateBindCtx(0, out var context));
            table.EnumRunning(out var monikers);
            var one = new IMoniker[1];
            while (monikers.Next(1, one, IntPtr.Zero) == 0)
            {
                one[0].GetDisplayName(context, null, out var name);
                if (name.StartsWith("!VisualStudio.DTE.", StringComparison.Ordinal) && name.EndsWith($":{processId}", StringComparison.Ordinal))
                {
                    table.GetObject(one[0], out var found);
                    return found;
                }
            }

            return null;
        }
    }
}
