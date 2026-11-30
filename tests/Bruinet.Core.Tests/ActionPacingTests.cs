using Bruinet.Core.Recording;

namespace Bruinet.Core.Tests;

[CollectionDefinition(nameof(ActionPacingTests), DisableParallelization = true)]
public sealed class ActionPacingCollection;

/// <summary>
/// The action pause of the scenes recording now. Two scenes may record at once (scenarios in two
/// collections), and end in either order: the pause stays while any of them records.
/// </summary>
[Collection(nameof(ActionPacingTests))]
public sealed class ActionPacingTests
{
    private static readonly TimeSpan Short = TimeSpan.FromMilliseconds(300);
    private static readonly TimeSpan Long = TimeSpan.FromMilliseconds(700);

    [Fact]
    public void WithNothingRecording_ThereIsNoPause()
        => Assert.Null(ActionPacing.Pause);

    [Fact]
    public void TwoScenesThatOverlap_KeepThePauseUntilTheLastEnds_WhicheverEndsFirst()
    {
        var first = ActionPacing.Begin(Long);
        var second = ActionPacing.Begin(Long);

        first.Dispose();
        Assert.Equal(Long, ActionPacing.Pause);

        second.Dispose();
        Assert.Null(ActionPacing.Pause);
    }

    [Fact]
    public void TwoScenesWithTheirOwnPause_TheLongerHolds_AndTheOtherIsLeftWhenItEnds()
    {
        using (ActionPacing.Begin(Short))
        {
            var longer = ActionPacing.Begin(Long);
            Assert.Equal(Long, ActionPacing.Pause);

            longer.Dispose();
            Assert.Equal(Short, ActionPacing.Pause);
        }

        Assert.Null(ActionPacing.Pause);
    }

    [Fact]
    public void AScopeDisposedTwice_EndsOnlyItself()
    {
        using var other = ActionPacing.Begin(Long);
        var scope = ActionPacing.Begin(Short);

        scope.Dispose();
        scope.Dispose();

        Assert.Equal(Long, ActionPacing.Pause);
    }

    [Fact]
    public void AZeroPause_PacesNothing()
    {
        using (ActionPacing.Begin(TimeSpan.Zero))
        {
            Assert.Null(ActionPacing.Pause);
        }
    }

    [Fact]
    public void WithNothingRecording_OrNoTyping_ATextIsWrittenOnce()
    {
        var written = new List<string>();
        ActionPacing.Type("demo", written.Add);
        using (ActionPacing.Begin(Short))
        {
            Assert.Null(ActionPacing.Typing);
            ActionPacing.Type("demo", written.Add);
        }

        Assert.Equal(["demo", "demo"], written);
        Assert.Equal(TimeSpan.Zero, ActionPacing.TypingTime("demo"));
    }

    [Fact]
    public void WithTyping_ATextIsWrittenACharacterAtATime_AndTakesItsTime()
    {
        var rate = TimeSpan.FromMilliseconds(40);
        var written = new List<string>();
        using (ActionPacing.Begin(TimeSpan.Zero, rate))
        {
            Assert.Equal(rate, ActionPacing.Typing);
            Assert.Equal(TimeSpan.FromMilliseconds(120), ActionPacing.TypingTime("demo"));

            var clock = System.Diagnostics.Stopwatch.StartNew();
            ActionPacing.Type("demo", written.Add);

            Assert.True(clock.Elapsed >= TimeSpan.FromMilliseconds(110), $"Typing took {clock.ElapsedMilliseconds} ms.");
        }

        Assert.Equal(["d", "de", "dem", "demo"], written);
        Assert.Null(ActionPacing.Typing);
    }

    [Fact]
    public void WithTyping_AnEmptyTextAndOneCharacter_AreWrittenOnce_AndACharacterOfTwoCodeUnitsStaysWhole()
    {
        var written = new List<string>();
        using (ActionPacing.Begin(TimeSpan.Zero, TimeSpan.FromMilliseconds(5)))
        {
            ActionPacing.Type(null, written.Add);
            ActionPacing.Type("a", written.Add);
            ActionPacing.Type("a\U0001F600b", written.Add);
        }

        Assert.Equal([string.Empty, "a", "a", "a\U0001F600", "a\U0001F600b"], written);
    }

    [Fact]
    public void WithTyping_ALongTextIsTypedFaster_SoItNeverTakesLongerThanTheLongest()
    {
        using (ActionPacing.Begin(TimeSpan.Zero, TimeSpan.FromMilliseconds(100)))
        {
            Assert.Equal(ActionPacing.LongestTyping, ActionPacing.TypingTime(new string('x', 500)));
        }
    }
}
