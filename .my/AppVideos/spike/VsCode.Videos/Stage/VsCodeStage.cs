using AppVideos.Shared;
using Bruinet.FlaUI.Windowing;

namespace VsCode.Videos.Stage;

/// <summary>
/// The stage: a VS Code of its own (its own user data and extensions folders, so a developer's windows,
/// settings, extensions and account are untouched), on a made-up folder, with its accessibility tree on.
/// VS Code is Chromium in a window: UI Automation reads its page as controls once the renderer's
/// accessibility is forced on, which is what the suite's page objects are written against.
/// </summary>
public static class VsCodeStage
{
    /// <summary>The picture: full HD, whatever the monitor.</summary>
    public static readonly System.Drawing.Size StageSize = new(1920, 1080);

    private static readonly TimeSpan StartTimeout = TimeSpan.FromMinutes(2);
    private static DesktopStage? _stage;

    public static SpikeDesktop Desktop { get; } = new("vscode");

    public static string Profile { get; } = Path.Combine(Desktop.Results, "profile");

    public static string Extensions { get; } = Path.Combine(Desktop.Results, "extensions");

    /// <summary>The folder the video opens: made again at each start.</summary>
    public static string Workspace { get; } = Path.Combine(Desktop.Results, "workspace");

    public static string Arguments
        => $"--user-data-dir \"{Profile}\" --extensions-dir \"{Extensions}\" --force-renderer-accessibility --disable-updates --skip-release-notes --new-window \"{Workspace}\"";

    public static string Code()
    {
        string[] places =
        [
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "Microsoft VS Code", "Code.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Microsoft VS Code", "Code.exe"),
        ];
        return places.FirstOrDefault(File.Exists) ?? throw new InvalidOperationException("No VS Code found (per user or per machine).");
    }

    /// <summary>A fresh profile and a fresh folder: before VS Code starts.</summary>
    public static void Reset()
    {
        Desktop.ClearNotes();
        foreach (var folder in new[] { Profile, Workspace })
        {
            // A VS Code closed a moment ago still holds its profile's files for a second or two.
            SpikeDesktop.Until(() => TryDelete(folder), $"the folder '{folder}' to be free of an earlier VS Code", TimeSpan.FromSeconds(20));
        }

        Directory.CreateDirectory(Path.Combine(Profile, "User"));
        Directory.CreateDirectory(Extensions);
        Directory.CreateDirectory(Workspace);

        // A quiet VS Code: no welcome page, no chat pane, no update or telemetry, no trust question.
        File.WriteAllText(Path.Combine(Profile, "User", "settings.json"), """
            {
              "workbench.startupEditor": "none",
              "workbench.tips.enabled": false,
              "workbench.secondarySideBar.defaultVisibility": "hidden",
              "chat.disableAIFeatures": true,
              "telemetry.telemetryLevel": "off",
              "update.mode": "none",
              "extensions.ignoreRecommendations": true,
              "security.workspace.trust.enabled": false,
              "window.restoreWindows": "none",
              "editor.accessibilitySupport": "off",
              "git.enabled": false
            }
            """);
        File.WriteAllText(Path.Combine(Workspace, "hello.py"), "print('Hello, video!')\n");
        File.WriteAllText(Path.Combine(Workspace, "notes.md"), "# Notes\n\nA second file, so the search has something to pass over.\n");
    }

    private static bool TryDelete(string folder)
    {
        try
        {
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, recursive: true);
            }

            return true;
        }
        catch (Exception held) when (held is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>Waits for the workbench, gives it the stage's size, puts it in front and closes the empty side bar.</summary>
    public static void Prepare(IWpfTestContext context, DesktopStage stage)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(stage);
        _stage = stage;
        var clock = System.Diagnostics.Stopwatch.StartNew();
        SpikeDesktop.Until(() => context.TryFindElement(Locator.ByControlTypeAndName("Tab", "Active View Switcher")) is not null, "VS Code's workbench", StartTimeout);
        Desktop.Note($"workbench after {clock.Elapsed.TotalSeconds:N1} s");
        var frame = stage.Place(StageSize);
        Desktop.Note($"stage {frame.Width}x{frame.Height} at {frame.X},{frame.Y}; the monitor is at {stage.Scale:P0} scaling");
        Desktop.Note(SpikeDesktop.BringToFront(stage) ? "in front: yes" : "in front: NO - Windows refused; pointer and keys will not reach it");

        // The chat pane's place stays open, empty, when chat is off: its own button closes it.
        if (context.TryFindElement(Locator.ByControlTypeAndName("Button", "Hide Secondary Side Bar (Ctrl+Alt+B)")) is { } hide)
        {
            hide.Click();
            Desktop.Note("closed the secondary side bar");
        }
    }

    /// <summary>Puts VS Code in front again when another window took its place: before the pointer or real keys.</summary>
    public static void EnsureInFront()
    {
        if (_stage is { IsInFront: false } stage)
        {
            Desktop.Note(SpikeDesktop.BringToFront(stage) ? "brought to the front again" : "NOT in front: Windows refused");
        }
    }
}
