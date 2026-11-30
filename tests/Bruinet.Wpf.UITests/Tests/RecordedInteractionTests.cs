using System.Drawing;
using Bruinet.Core.Recording;
using Bruinet.Wpf.UITests.Fixtures;
using Bruinet.Wpf.UITests.PageObjects;

namespace Bruinet.Wpf.UITests.Tests;

/// <summary>
/// A recording's touch marks (AD-024) on WPF: an action reports itself to the interaction log, over
/// its control, in physical pixels as the video's frames are.
/// </summary>
[Collection("WPF UITests")]
public class RecordedInteractionTests
{
    private readonly WpfSampleFixture _fixture;

    public RecordedInteractionTests(WpfSampleFixture fixture) => _fixture = fixture;

    [Fact]
    public void AClick_AndTypedText_AreLogged_OverTheirControls_InPhysicalPixels()
    {
        var shell = new ShellPage(_fixture.Context);
        shell.WaitLoaded(true);
        var log = new Log();
        var target = ((IRecordable)_fixture.Context).RecordingTarget;
        Assert.NotNull(target);

        Rectangle button;
        using (Interactions.Begin(target, log))
        {
            button = shell.NavLoginButtonOnScreen;
            var login = shell.NavigateToLogin();
            login.UsernameTextBox.SetText("demo");
        }

        var tap = log.Taken[0];
        Assert.Equal(InteractionKind.Tap, tap.Kind);
        Assert.Equal("NavLoginButton", tap.Label);
        Assert.False(tap.Bounds.IsEmpty);
        Assert.Equal(button, tap.Bounds);

        var typed = Assert.Single(log.Taken, interaction => interaction.Kind == InteractionKind.Type);
        Assert.Equal("UsernameTextBox", typed.Label);
        Assert.False(typed.Bounds.IsEmpty);
    }

    [Fact]
    public void WhileASceneRecordsWithTyping_TextIsTyped_AndItsMarkLastsAsLong()
    {
        var shell = new ShellPage(_fixture.Context);
        shell.WaitLoaded(true);
        var login = shell.NavigateToLogin();
        var log = new Log();
        var target = ((IRecordable)_fixture.Context).RecordingTarget;
        Assert.NotNull(target);

        var clock = System.Diagnostics.Stopwatch.StartNew();
        using (ActionPacing.Begin(TimeSpan.Zero, TimeSpan.FromMilliseconds(50)))
        using (Interactions.Begin(target, log))
        {
            login.UsernameTextBox.SetText("typed");
        }

        // Five characters, 50 ms after each but the last: the text is whole, and it took its time.
        login.UsernameTextBox.AssertText("typed");
        Assert.True(clock.Elapsed >= TimeSpan.FromMilliseconds(190), $"Typing took {clock.ElapsedMilliseconds} ms.");
        var typed = Assert.Single(log.Taken, interaction => interaction.Kind == InteractionKind.Type);
        Assert.Equal(TimeSpan.FromMilliseconds(200), typed.Duration);
    }

    private sealed class Log : IInteractionLog
    {
        public List<Interaction> Taken { get; } = [];

        public void Add(Interaction interaction) => Taken.Add(interaction);
    }
}
