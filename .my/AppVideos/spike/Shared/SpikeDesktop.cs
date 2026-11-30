using System.Diagnostics;
using System.Runtime.InteropServices;
using Bruinet.FlaUI.Windowing;

namespace AppVideos.Shared;

/// <summary>
/// What every video suite of the spike needs from the desktop and is not Bruinet's to give: its results
/// folder, its notes, a wait, and putting its app in front (Bruinet's Windows layer takes no foreground
/// and sends no input, AD-005).
/// </summary>
public sealed class SpikeDesktop(string app)
{
    private static readonly TimeSpan Poll = TimeSpan.FromMilliseconds(250);

    public static string Root { get; } = FindRoot();

    /// <summary>The app's folder under the repository's results: its profile, its content, its notes.</summary>
    public string Results { get; } = Path.Combine(Root, "TestResults", "appvideos", app);

    public string NotesPath => Path.Combine(Results, "spike-notes.log");

    /// <summary>What a run found out, a line each.</summary>
    public void Note(string line)
    {
        Directory.CreateDirectory(Results);
        File.AppendAllText(NotesPath, $"{DateTime.Now:HH:mm:ss.fff} {line}{Environment.NewLine}");
    }

    public void ClearNotes()
    {
        Directory.CreateDirectory(Results);
        File.WriteAllText(NotesPath, string.Empty);
    }

    /// <summary>Whether a recording is being made: only then is a window given the stage's size.</summary>
    public static bool Recording => !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("BRUINET_RECORD"));

    /// <summary>
    /// Puts the app in front: asked plainly, then once more after an Alt tap, the one way Windows lets a
    /// process that is not in front change which window is. On a locked screen Windows refuses both.
    /// </summary>
    public static bool BringToFront(DesktopStage stage)
    {
        ArgumentNullException.ThrowIfNull(stage);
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

    public static void Until(Func<bool> condition, string what, TimeSpan timeout)
    {
        ArgumentNullException.ThrowIfNull(condition);
        var clock = Stopwatch.StartNew();
        while (!condition())
        {
            if (clock.Elapsed > timeout)
            {
                throw new TimeoutException($"Waited {timeout.TotalSeconds:N0} s for {what}.");
            }

            Thread.Sleep(Poll);
        }
    }

    /// <summary>Where a window is and whether it is maximized: to give a person's own app back as it was.</summary>
    public static WindowPlacement PlacementOf(nint window)
    {
        var placement = new WindowPlacement { Length = Marshal.SizeOf<WindowPlacement>() };
        return GetWindowPlacement(window, ref placement) ? placement : throw new InvalidOperationException("The window's place could not be read.");
    }

    public static void Restore(nint window, WindowPlacement placement) => SetWindowPlacement(window, ref placement);

    [StructLayout(LayoutKind.Sequential)]
    public struct WindowPlacement
    {
        public int Length;
        public int Flags;
        public int ShowCommand;
        public System.Drawing.Point Minimized;
        public System.Drawing.Point Maximized;
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [DllImport("user32.dll")]
    private static extern bool GetWindowPlacement(nint window, ref WindowPlacement placement);

    [DllImport("user32.dll")]
    private static extern bool SetWindowPlacement(nint window, ref WindowPlacement placement);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(nint window);

    [DllImport("user32.dll")]
    private static extern void keybd_event(byte key, byte scan, uint flags, nuint extra);

    private static string FindRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Bruinet.sln")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException("No Bruinet.sln above the output.");
    }
}
