using Bruinet.Narrator;

namespace Bruinet.Narrator.Tests;

/// <summary>
/// What a script says before anything is recorded: how long each part will be, and the script with its
/// recorded scenes left out, for a look at the slides alone.
/// </summary>
public sealed class BddVideoLengthTests
{
    private const string Script = """
        # Video: How it works

        ## Slide: Opening

        | Field | Value |
        | --- | --- |
        | Layout | Title |
        | Hold | 4 |

        ## Scene: Adding

        Scenario: Features/todo.feature.md#Adding

        | Step | Say |
        | --- | --- |
        | When I tap Add | Tap Add, and the form opens with nothing in it. |
        | Then the form is empty | Every field starts empty. |

        ## Slide: Closing

        Say: That is all there is to it.

        | Field | Value |
        | --- | --- |
        | Layout | Title |
        """;

    [Fact]
    public void A_slides_length_is_its_hold_and_a_scenes_is_the_least_its_lines_take()
    {
        var script = BddVideoScriptParser.Parse(Script, "how.video.md").Script!;

        var parts = BddVideoLength.Of(script, TimeSpan.FromSeconds(1));

        Assert.Equal(["Opening", "Adding", "Closing"], parts.Select(part => part.Name));
        Assert.Equal([false, true, false], parts.Select(part => part.AtLeast));
        Assert.Equal(TimeSpan.FromSeconds(4), parts[0].Length);
        Assert.True(parts[1].Length > TimeSpan.FromSeconds(4), parts[1].Length.ToString());
        Assert.True(parts[2].Length > TimeSpan.FromSeconds(1), parts[2].Length.ToString());
        Assert.Equal(parts[0].Length + parts[1].Length + parts[2].Length, BddVideoLength.Total(parts));
    }

    [Theory]
    [InlineData(5, "0:05")]
    [InlineData(125, "2:05")]
    [InlineData(59.6, "1:00")]
    public void A_length_is_shown_as_minutes_and_seconds(double seconds, string shown)
        => Assert.Equal(shown, BddVideoLength.Show(TimeSpan.FromSeconds(seconds)));

    [Fact]
    public void A_draft_has_a_card_where_each_recorded_scene_will_be_and_keeps_the_slides()
    {
        var draft = BddVideoDraft.WithoutScenes(Script, "how.video.md");

        var script = BddVideoScriptParser.Parse(draft, "how.video.md").Script!;
        Assert.Equal(["Opening", "Adding", "Closing"], script.Scenes.Select(scene => scene.Name));
        Assert.All(script.Scenes, scene => Assert.NotNull(scene.Slide));
        Assert.Contains("A recorded scene comes here: 2 lines", script.Scenes[1].Slide!.Subtitle);
        Assert.DoesNotContain("Scenario:", draft);
        Assert.Contains("Say: That is all there is to it.", draft);
    }

    [Fact]
    public void A_script_with_errors_is_not_made_into_a_draft()
        => Assert.Equal("no script", BddVideoDraft.WithoutScenes("no script", "how.video.md"));

    [Theory]
    [InlineData("2:00", 120)]
    [InlineData("0:45", 45)]
    [InlineData("90", 90)]
    public void A_length_is_minutes_and_seconds_or_seconds(string text, int seconds)
        => Assert.Equal(TimeSpan.FromSeconds(seconds), BddVideoLength.TryParse(text));

    [Theory]
    [InlineData("2:5")]
    [InlineData("two minutes")]
    [InlineData("0")]
    [InlineData("1:2:3")]
    public void What_is_no_length_is_refused(string text) => Assert.Null(BddVideoLength.TryParse(text));

    [Fact]
    public void A_script_longer_than_its_Length_is_warned_naming_its_longest_part()
    {
        static string With(string length) => Script.Replace("# Video: How it works", "# Video: How it works\n\n| Field | Value |\n| --- | --- |\n| Length | " + length + " |", StringComparison.Ordinal);
        var over = BddVideoScriptCheck.Check(With("0:05"), "how.video.md", configDirectory: Path.GetTempPath());
        var within = BddVideoScriptCheck.Check(With("2:00"), "how.video.md", configDirectory: Path.GetTempPath());

        var warning = Assert.Single(over.Diagnostics, diagnostic => diagnostic.Code == BddVideoScriptCheck.LengthCode);
        Assert.Equal(BddDiagnosticSeverity.Warning, warning.Severity);
        Assert.Contains("over the Length of 0:05", warning.Message, StringComparison.Ordinal);
        Assert.Contains("'Adding'", warning.Message, StringComparison.Ordinal);
        Assert.Equal(5, warning.Location.LineNumber);
        Assert.DoesNotContain(within.Diagnostics, diagnostic => diagnostic.Code == BddVideoScriptCheck.LengthCode);
    }
}
