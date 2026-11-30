using FlaUI.Core.WindowsAPI;

namespace Bruinet.FlaUI.Tests;

/// <summary>A keyboard shortcut as a person writes it, read into the keys to hold and the key to press.</summary>
public class KeyChordTests
{
    [Fact]
    public void KeysJoinedByPlus_AreHeldInOrder_AndTheLastIsPressed()
    {
        var chord = Assert.Single(KeyChord.Parse("Ctrl+Shift+N"));

        Assert.Equal([VirtualKeyShort.CONTROL, VirtualKeyShort.SHIFT], chord.Modifiers);
        Assert.Equal(VirtualKeyShort.KEY_N, chord.Key);
        Assert.Equal("Ctrl+Shift+N", chord.Label);
    }

    [Theory]
    [InlineData("control + shift + n", "Ctrl+Shift+N")]
    [InlineData("alt+f4", "Alt+F4")]
    [InlineData("Windows+E", "Win+E")]
    [InlineData("ctrl+return", "Ctrl+Enter")]
    [InlineData("Escape", "Esc")]
    [InlineData("F5", "F5")]
    [InlineData("Ctrl+7", "Ctrl+7")]
    public void NamesAreReadWithoutCase_AndWrittenOneWay(string keys, string label)
        => Assert.Equal(label, KeyChord.LabelOf(KeyChord.Parse(keys)));

    [Fact]
    public void PressesInARow_AreSeparatedByAComma()
    {
        var chords = KeyChord.Parse("Ctrl+K, Ctrl+C");

        Assert.Equal(2, chords.Count);
        Assert.Equal(VirtualKeyShort.KEY_K, chords[0].Key);
        Assert.Equal(VirtualKeyShort.KEY_C, chords[1].Key);
        Assert.Equal("Ctrl+K, Ctrl+C", KeyChord.LabelOf(chords));
    }

    [Fact]
    public void AFunctionKeyAndANamedKey_HaveTheirOwnCodes()
    {
        Assert.Equal(VirtualKeyShort.F5, Assert.Single(KeyChord.Parse("Ctrl+F5")).Key);
        Assert.Equal(VirtualKeyShort.F12, Assert.Single(KeyChord.Parse("F12")).Key);
        Assert.Equal(VirtualKeyShort.NEXT, Assert.Single(KeyChord.Parse("PageDown")).Key);
        Assert.Empty(Assert.Single(KeyChord.Parse("Tab")).Modifiers);
    }

    [Theory]
    [InlineData("Ctrl+Hyper+N", "'Hyper'")]
    [InlineData("Ctrl+Shift", "'Shift'")]
    [InlineData("Ctrl+F25", "'F25'")]
    [InlineData("Ctrl+", "''")]
    [InlineData("Ctrl+NN", "'NN'")]
    public void APartThatNamesNoKey_IsRefused_NamingIt(string keys, string named)
    {
        var error = Assert.Throws<ArgumentException>(() => KeyChord.Parse(keys));

        Assert.Contains(named, error.Message, StringComparison.Ordinal);
        Assert.Contains(keys, error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData(",")]
    public void NothingAtAll_IsRefused(string keys)
        => Assert.ThrowsAny<ArgumentException>(() => KeyChord.Parse(keys));
}
