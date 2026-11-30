using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;

namespace VisualStudio.Videos.Stage;

/// <summary>
/// The stage: a Visual Studio of its own (a root suffix, so a developer's instances and settings are
/// untouched), in front, maximized, with nothing open; and the folder its projects go in.
/// </summary>
public static class VisualStudioStage
{
    public const string RootSuffix = "BruinetVideo";

    private static readonly TimeSpan StartTimeout = TimeSpan.FromMinutes(3);
    private static readonly TimeSpan Poll = TimeSpan.FromMilliseconds(250);
    private static readonly List<nint> Consoles = [];
    private static ProcessWindowsDriver? _driver;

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

    public static ProcessWindowsDriver Start()
    {
        Directory.CreateDirectory(Results);
        File.WriteAllText(NotesPath, string.Empty);
        if (Directory.Exists(ProjectsFolder))
        {
            Directory.Delete(ProjectsFolder, recursive: true);
        }

        Directory.CreateDirectory(ProjectsFolder);

        var clock = Stopwatch.StartNew();
        // Started with the test host's environment taken out: dotnet test sets MSBuild and .NET host
        // variables for its own children, and a Visual Studio that inherits them builds differently.
        var start = new ProcessStartInfo(Devenv(), $"/rootSuffix {RootSuffix}") { UseShellExecute = false };
        var inherited = start.Environment.Keys
            .Where(name => name.StartsWith("MSBUILD", StringComparison.OrdinalIgnoreCase) || name.StartsWith("DOTNET", StringComparison.OrdinalIgnoreCase)
                || name.StartsWith("VSTEST", StringComparison.OrdinalIgnoreCase) || name.StartsWith("NUGET", StringComparison.OrdinalIgnoreCase)
                || name.StartsWith("COREHOST", StringComparison.OrdinalIgnoreCase) || name.StartsWith("BRUINET", StringComparison.OrdinalIgnoreCase))
            .ToList();
        foreach (var name in inherited)
        {
            start.Environment.Remove(name);
        }

        Note($"taken out of Visual Studio's environment: {string.Join(", ", inherited)}");
        var devenv = Process.Start(start)
            ?? throw new InvalidOperationException("Visual Studio did not start.");
        var driver = _driver = new ProcessWindowsDriver(devenv);

        // The start window first; "Continue without code" leaves it for the main window.
        var skip = Locator.ByAutomationId("button_Skip");
        var menu = Locator.ByAutomationId("MenuBar");
        Until(() => driver.FindElements(skip).Count > 0 || driver.FindElements(menu).Count > 0, "Visual Studio's first window");
        Note($"first window after {clock.Elapsed.TotalSeconds:N1} s");
        if (driver.FindElements(menu).Count == 0)
        {
            driver.FindElements(skip)[0].Click();
            Until(() => driver.FindElements(menu).Count > 0, "Visual Studio's main window");
        }

        Note($"main window after {clock.Elapsed.TotalSeconds:N1} s");
        var main = driver.FrontHandle;
        Win32.Maximize(main);
        Note(Win32.BringToFront(main) ? "in front: yes" : "in front: NO - Windows refused; the monitor recording shows whatever is in front");
        Tidy(devenv.Id);
        return driver;
    }

    public static void Stop()
    {
        foreach (var console in Consoles)
        {
            Win32.Close(console);
        }

        _driver?.Quit();
        _driver?.Dispose();
    }

    /// <summary>
    /// Waits for the debug console (a window of another process) and for <paramref name="text"/> in
    /// it. The window is the fact asserted; whether its text can be read is noted, not required.
    /// </summary>
    public static void WaitForConsole(string text, TimeSpan timeout)
    {
        var clock = Stopwatch.StartNew();
        (nint Handle, int ProcessId, string Title) console = default;
        Until(
            () =>
            {
                console = Win32.VisibleWindows().FirstOrDefault(window =>
                    window.ProcessId != _driver!.Process.Id
                    && (window.Title.Contains("Debug Console", StringComparison.OrdinalIgnoreCase) || window.Title.Contains("HelloVideo.exe", StringComparison.OrdinalIgnoreCase)));
                return console.Handle != 0;
            },
            "the console window",
            timeout);
        Consoles.Add(console.Handle);
        foreach (var other in Win32.VisibleWindows().Where(window => window.ProcessId != _driver!.Process.Id && IsTerminal(window.ProcessId)))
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
