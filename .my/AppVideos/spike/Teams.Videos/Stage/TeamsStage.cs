using System.Diagnostics;
using AppVideos.Shared;
using Bruinet.FlaUI.Windowing;

namespace Teams.Videos.Stage;

/// <summary>
/// The stage: the Teams that is running, signed in as whoever is at the machine. Teams has no profile of
/// its own to start beside a person's, so the suite attaches to its window and never starts, stops or
/// signs in. That makes the rules strict: the scenarios only look around (no message, call or meeting is
/// made), the window is given its size only for a recording and gets its place back afterwards, and a
/// video's script blurs everything that is the person's.
/// </summary>
public static class TeamsStage
{
    /// <summary>The picture: full HD, whatever the monitor.</summary>
    public static readonly System.Drawing.Size StageSize = new(1920, 1080);

    private static SpikeDesktop.WindowPlacement? _before;
    private static nint _window;

    public static SpikeDesktop Desktop { get; } = new("teams");

    /// <summary>The main window of the running Teams.</summary>
    /// <exception cref="InvalidOperationException">Teams is not running with a window.</exception>
    public static nint Window()
    {
        foreach (var process in Process.GetProcessesByName("ms-teams"))
        {
            using (process)
            {
                if (process.MainWindowHandle != 0)
                {
                    return process.MainWindowHandle;
                }
            }
        }

        throw new InvalidOperationException("Teams is not running with a window. Start Teams and sign in: this suite attaches to it and never starts it or signs in.");
    }

    /// <summary>Waits for Teams' page; for a recording, gives the window the stage's size and puts it in front.</summary>
    public static void Prepare(IWpfTestContext context, DesktopStage stage)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(stage);
        Desktop.ClearNotes();
        SpikeDesktop.Until(() => context.TryFindElement(Locator.ByAutomationId("ms-searchux-input")) is not null, "Teams' page", TimeSpan.FromSeconds(30));
        if (!SpikeDesktop.Recording)
        {
            Desktop.Note("no recording: the window is left where it is, and nothing is put in front");
            return;
        }

        _window = stage.Window;
        _before = SpikeDesktop.PlacementOf(_window);
        var frame = stage.Place(StageSize);
        Desktop.Note($"stage {frame.Width}x{frame.Height} at {frame.X},{frame.Y}; the monitor is at {stage.Scale:P0} scaling");
        Desktop.Note(SpikeDesktop.BringToFront(stage) ? "in front: yes" : "in front: NO - Windows refused; the recording shows whatever is in front");
    }

    /// <summary>Gives the window back its place, when a recording moved it.</summary>
    public static void Restore()
    {
        if (_before is { } before)
        {
            SpikeDesktop.Restore(_window, before);
            _before = null;
            Desktop.Note("the window has its place back");
        }
    }
}
