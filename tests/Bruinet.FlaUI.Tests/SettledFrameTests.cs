namespace Bruinet.FlaUI.Tests;

/// <summary>A still of a desktop window is taken once two captures in a row agree, not on the first capture.</summary>
public class SettledFrameTests
{
    [Fact]
    public void WhileThePictureChanges_ItWaits_AndReturnsTheFirstThatRepeats()
    {
        var frames = new Frames([1], [2], [3], [3], [4]);

        var still = SettledFrame.Take(frames.Next, () => { }, () => false);

        Assert.Equal([3], still);
        Assert.Equal(4, frames.Taken);
    }

    [Fact]
    public void AStillWindow_CostsTwoCaptures()
    {
        var frames = new Frames([7], [7]);

        Assert.Equal([7], SettledFrame.Take(frames.Next, () => { }, () => false));
        Assert.Equal(2, frames.Taken);
    }

    [Fact]
    public void APictureThatNeverSettles_GivesTheLatest_AtTheBound()
    {
        var frames = new Frames([1], [2], [3], [4], [5]);

        var still = SettledFrame.Take(frames.Next, () => { }, () => frames.Taken >= 3);

        Assert.Equal([3], still);
        Assert.Equal(3, frames.Taken);
    }

    private sealed class Frames(params byte[][] frames)
    {
        public int Taken { get; private set; }

        public byte[] Next() => frames[Taken++];
    }
}
