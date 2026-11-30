using Bruinet.Wpf.UITests.Fixtures;
using Bruinet.Wpf.UITests.PageObjects;

namespace Bruinet.Wpf.UITests.Tests;

/// <summary>
/// An app with more than one top-level window: a window with no owner is searched when the main
/// window has no match, and a main window the app replaces is followed. On an app of its own, so the
/// other tests keep the window they started with.
/// </summary>
[Collection("WPF UITests")]
public class AppWindowsTests : IClassFixture<AppWindowsTests.OwnApp>
{
    private readonly WpfTestContext _context;

    public AppWindowsTests(OwnApp app) => _context = app.Context;

    [Fact]
    public void AWindowWithNoOwner_IsSearched_WhenTheMainWindowHasNoMatch()
    {
        var shell = new ShellPage(_context);
        shell.WaitLoaded(true);

        var tool = shell.OpenToolWindow();

        tool.ToolWindowText.AssertText("A window of its own");
        shell.NavHomeButton.AssertVisible();
        tool.Close();
    }

    [Fact]
    public void AMainWindowTheAppReplaces_IsFollowed()
    {
        var shell = new ShellPage(_context);
        shell.WaitLoaded(true);
        var before = _context.RecordingTarget;
        Assert.NotNull(before);
        var number = int.Parse(shell.MainWindowNumberText.GetText()!["Main window ".Length..], System.Globalization.CultureInfo.InvariantCulture);

        shell.ReplaceMainWindow(number + 1);

        // What a recording would record is the new window, and it is driven as the first one was.
        Assert.IsType<Bruinet.Core.Recording.RecordingTarget.Window>(_context.RecordingTarget);
        Assert.NotEqual(before, _context.RecordingTarget);
        var login = shell.NavigateToLogin();
        Assert.True(login.IsLoaded());
    }

    /// <summary>An app for this class alone: its tests change which window is the main one.</summary>
    public sealed class OwnApp : WpfSampleFixture;
}
