namespace Bruinet.Narrator.Tests;

/// <summary>The cards a script's fields make: an opening card of its title, and an end card of what to watch next.</summary>
public sealed class BddVideoCardsTests
{
    [Fact]
    public void Card_on_opens_on_the_title_with_series_and_number_and_Next_ends_on_what_to_watch_next()
    {
        var parse = BddVideoScriptParser.Parse("""
            # Video: A day in one team

            | Field | Value |
            | --- | --- |
            | Card | on |
            | Series | Bruinet in two minutes |
            | Number | 3 |
            | Next | The video that made itself |

            ## Slide: Middle

            | Field | Value |
            | --- | --- |
            | Layout | Title |
            | Hold | 2 |

            ## Scene: Run
            Scenario: Features/a.feature.md#A
            Label: Morning

            | Step | Say |
            | --- | --- |
            """, "a.video.md");

        Assert.DoesNotContain(parse.Diagnostics, diagnostic => diagnostic.Severity == BddDiagnosticSeverity.Error);
        var scenes = parse.Script!.Scenes;
        Assert.Equal(["A day in one team", "Middle", "Run", "Next"], scenes.Select(scene => scene.Name));
        Assert.Equal(("Bruinet in two minutes · 3", TimeSpan.FromSeconds(BddVideoCards.OpeningSeconds)), (scenes[0].Slide!.Subtitle, scenes[0].Slide!.Hold));
        Assert.Equal("The video that made itself", scenes[^1].Slide!.Subtitle);
        Assert.Null(scenes[0].Intro);
        // The label moved with its scene, from the second part to the third.
        Assert.Equal(3, Assert.Single(parse.Script.Look.Labels).Number);
    }

    [Fact]
    public void Without_the_fields_there_are_no_cards_and_a_Card_that_is_none_is_an_error()
    {
        var plain = BddVideoScriptParser.Parse("# Video: V\n\n## Slide: S\n\n| Field | Value |\n| --- | --- |\n| Layout | Title |\n", "v.video.md");
        var wrong = BddVideoScriptParser.Parse("# Video: V\n\n| Field | Value |\n| --- | --- |\n| Card | yes |\n", "v.video.md");

        Assert.Equal(["S"], plain.Script!.Scenes.Select(scene => scene.Name));
        Assert.Equal((BddVideoScriptParser.BadValueCode, 5), Assert.Single(wrong.Diagnostics, diagnostic => diagnostic.Severity == BddDiagnosticSeverity.Error) is var error ? (error.Code, error.Location.LineNumber) : default);
    }
}
