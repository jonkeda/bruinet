using Bruinet.Bdd;

namespace Bruinet.Narrator.Tests;

public sealed class BddVideoBriefTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("bruinet-brief-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void More_words_than_the_length_leaves_time_for_is_a_warning()
    {
        var words = string.Join(' ', Enumerable.Repeat("word", 30));
        var calm = Check($"# Video: V\n\n| Field | Value |\n| --- | --- |\n| Length | 0:20 |\n\n## Slide: S\n\n| Field | Value |\n| --- | --- |\n| Layout | Title |\n\n{words}.\n");
        var hurried = Check($"# Video: V\n\n| Field | Value |\n| --- | --- |\n| Length | 0:10 |\n\n## Slide: S\n\n| Field | Value |\n| --- | --- |\n| Layout | Title |\n\n{words}.\n");

        Assert.DoesNotContain(calm.Diagnostics, diagnostic => diagnostic.Code == BddVideoBudget.Code);
        Assert.Contains(hurried.Diagnostics, diagnostic => diagnostic.Code == BddVideoBudget.Code && diagnostic.Message.StartsWith("30 words in 0:10 is 3.0 a second", StringComparison.Ordinal));
        Assert.Equal(3, BddVideoBudget.Words("Say <emphasis>this</emphasis> now"));
    }

    [Fact]
    public void A_made_video_that_talks_too_fast_or_without_a_pause_is_said()
    {
        var fast = new BddSceneTimeline(1, "Fast", null, "v.mp4", 10, BddStepResultStatus.Passed, [], [new BddTimedClip(string.Join(' ', Enumerable.Repeat("word", 30)), null, 0, 10)], []);
        var talks = Enumerable.Range(0, 14).Select(index => new BddTimedClip("Five words in this line.", null, (index * 5) + 0.2, (index * 5) + 5)).ToList();
        var long1 = new BddSceneTimeline(2, "Long", null, "v.mp4", 72, BddStepResultStatus.Passed, [], talks, []);

        var warnings = BddVideoBudget.Warnings(new BddVideoTimeline("V", [fast, long1]));

        Assert.Equal(2, warnings.Count);
        Assert.StartsWith("Part 1 (Fast) says 30 words in 10 s", warnings[0], StringComparison.Ordinal);
        Assert.StartsWith("The voice talks from 0:00 to 1:10 without a pause", warnings[1], StringComparison.Ordinal);
    }

    [Fact]
    public void A_brief_is_read_and_the_script_is_checked_against_it()
    {
        File.WriteAllText(Path.Combine(_folder, "v.brief.md"), """
            # Brief: V

            | Field | Value |
            | --- | --- |
            | Kind | Explainer |
            | Audience | <one> |
            | One idea | Every switch is one word |
            | Action | Run the reader |
            | Length | 0:20 → 46 words |

            ## Claims

            | Claim the voice makes | Where it is shown |
            | --- | --- |
            | The table is checked | `Run \| bruinet migrate routes check` |
            | It took ten minutes | the metrics |
            """);
        var check = Check("""
            # Video: V

            | Field | Value |
            | --- | --- |
            | Card | on |

            ## Slide: An opening without words

            | Field | Value |
            | --- | --- |
            | Layout | Title |
            | Hold | 4 |

            ## Slide: The table

            | Field | Value |
            | --- | --- |
            | Layout | Terminal |
            | Run | bruinet migrate routes check |

            The table is checked.

            ## Slide: The end

            | Field | Value |
            | --- | --- |
            | Layout | Title |
            """);

        var brief = check.Diagnostics.Where(diagnostic => diagnostic.Location?.FilePath?.EndsWith(".brief.md", StringComparison.Ordinal) == true).ToList();

        Assert.All(brief, diagnostic => Assert.Equal(BddDiagnosticSeverity.Warning, diagnostic.Severity));
        Assert.Contains(brief, diagnostic => diagnostic.Code == BddVideoBrief.Code && diagnostic.Message == "The brief does not say its Audience: a person decides these before the script is written.");
        Assert.Contains(brief, diagnostic => diagnostic.Code == BddVideoBrief.Code && diagnostic.Message.StartsWith("The first words come after 8 s", StringComparison.Ordinal));
        Assert.Contains(brief, diagnostic => diagnostic.Code == BddVideoBrief.Code && diagnostic.Message.StartsWith("The video ends with no words and no Next card", StringComparison.Ordinal));
        var claim = Assert.Single(brief, diagnostic => diagnostic.Code == BddVideoBrief.ClaimCode);
        Assert.Contains("It took ten minutes", claim.Message, StringComparison.Ordinal);
        Assert.Equal(16, claim.Location!.LineNumber);
    }

    [Fact]
    public void A_training_part_over_six_minutes_and_an_unknown_kind_are_said()
    {
        var training = BddVideoBrief.Parse("| Field | Value |\n| --- | --- |\n| Kind | Training |\n| Length | 8:00 |\n", "t.brief.md");
        var unknown = BddVideoBrief.Parse("| Field | Value |\n| --- | --- |\n| Kind | Movie |\n", "u.brief.md");
        var script = BddVideoScriptParser.Parse("# Video: V\n\n## Slide: S\n\n| Field | Value |\n| --- | --- |\n| Layout | Title |\n\nHello.\n", "v.video.md").Script!;
        var said = new List<string>();

        training.Check(script, (_, _, message, _) => said.Add(message));
        unknown.Check(script, (_, _, message, _) => said.Add(message));

        Assert.Contains(said, message => message.StartsWith("A training part over 6 minutes", StringComparison.Ordinal));
        Assert.Contains(said, message => message.StartsWith("The Kind 'Movie' is none of", StringComparison.Ordinal));
    }

    [Fact]
    public void A_training_part_without_practice_and_a_question_is_said()
    {
        var training = BddVideoBrief.Parse("| Field | Value |\n| --- | --- |\n| Kind | Training |\n| Length | 2:00 |\n", "t.brief.md");
        const string Practice = "## Slide: Try\n\n| Field | Value |\n| --- | --- |\n| Layout | Practice |\n\n- Run it\n\nNow you.\n\n";
        const string Question = "## Slide: Check\n\n| Field | Value |\n| --- | --- |\n| Layout | Question |\n| Answer | B |\n\n- A\n- B\n\nWhich?\n\n";
        string? Said(string slides)
        {
            var script = BddVideoScriptParser.Parse("# Video: V\n\n" + slides, "v.video.md").Script!;
            var said = new List<string>();
            training.Check(script, (_, _, message, _) => said.Add(message));
            return said.FirstOrDefault(message => message.StartsWith("A training part with no", StringComparison.Ordinal));
        }

        Assert.Equal("A training part with no Layout | Question slide only tells: let the viewer try the step and check it.", Said(Practice));
        Assert.Contains("no Layout | Practice and no Layout | Question", Said("## Slide: S\n\n| Field | Value |\n| --- | --- |\n| Layout | Title |\n\nHello.\n"), StringComparison.Ordinal);
        Assert.Null(Said(Practice + Question));
    }

    private BddVideoScriptCheck Check(string text) => BddVideoScriptCheck.Check(text, Path.Combine(_folder, "v.video.md"));
}
