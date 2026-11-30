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
    private const int WaitMs = 10_000;

    private static readonly Locator ToolText = Locator.ByAutomationId("ToolWindowText");

    private readonly WpfTestContext _context;

    public AppWindowsTests(OwnApp app) => _context = app.Context;

    [Fact]
    public void AWindowWithNoOwner_IsSearched_WhenTheMainWindowHasNoMatch()
    {
        new ShellPage(_context).WaitLoaded(true);

        _context.FindElement(Locator.ByAutomationId("OpenToolWindowButton")).Click();

        Assert.True(_context.WaitFirst(WaitMs, () => _context.TryFindElement(ToolText) is not null) >= 0, "The tool window's text was not found.");
        Assert.Equal("A window of its own", _context.FindElement(ToolText).Text);
        Assert.NotNull(_context.TryFindElement(Locator.ByAutomationId("NavHomeButton")));

        _context.FindElement(Locator.ByAutomationId("ToolWindowCloseButton")).Click();
        Assert.True(_context.WaitFirst(WaitMs, () => _context.TryFindElement(ToolText) is null) >= 0, "The tool window stayed open.");
    }

    [Fact]
    public void AMainWindowTheAppReplaces_IsFollowed()
    {
        var shell = new ShellPage(_context);
        shell.WaitLoaded(true);
        var before = _context.RecordingTarget;
        Assert.NotNull(before);

        _context.FindElement(Locator.ByAutomationId("ReplaceMainWindowButton")).Click();

        Assert.True(
            _context.WaitFirst(WaitMs, () => _context.TryFindElement(Locator.ByAutomationId("NavHomeButton")) is not null && _context.RecordingTarget != before) >= 0,
            "The new main window was not found.");

        // What a recording would record is the new window, and it is driven as the first one was.
        Assert.IsType<Bruinet.Core.Recording.RecordingTarget.Window>(_context.RecordingTarget);
        Assert.NotEqual(before, _context.RecordingTarget);
        var login = shell.NavigateToLogin();
        Assert.True(login.IsLoaded());
    }

    /// <summary>An app for this class alone: its tests change which window is the main one.</summary>
    public sealed class OwnApp : WpfSampleFixture;
}
