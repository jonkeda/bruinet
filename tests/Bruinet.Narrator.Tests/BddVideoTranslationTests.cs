namespace Bruinet.Narrator.Tests;

/// <summary>
/// A script in another language follows its original: the same scenes, a line for every line, the
/// same speeds. The check says where it does not.
/// </summary>
public sealed class BddVideoTranslationTests
{
    private const string Original = """
        # Video: How it works

        ## Slide: Welcome

        | Field | Value |
        | --- | --- |
        | Layout | Title |

        This is the app.

        ## Scene: Build

        Scenario: Features/A.feature.md#A.1

        We build it.

        | Step | Say | Speed |
        | --- | --- | --- |
        | When I build | It builds now. | 8x |
        | Then I see it | There it is. | |

        That was all.
        """;

    [Theory]
    [InlineData(@"C:\v\how.nl.video.md", "nl", @"C:\v\how.video.md")]
    [InlineData(@"C:\v\how.pt-BR.video.md", "pt-BR", @"C:\v\how.video.md")]
    [InlineData(@"C:\v\release.2.de.video.md", "de", @"C:\v\release.2.video.md")]
    public void A_scripts_file_name_says_its_language_and_which_script_it_follows(string path, string language, string original)
    {
        Assert.Equal(language, BddVideoTranslation.LanguageOf(path));
        Assert.Equal(original, BddVideoTranslation.OriginalOf(path));
    }

    [Theory]
    [InlineData(@"C:\v\how.video.md")]
    [InlineData(@"C:\v\how.2.video.md")]
    [InlineData(@"C:\v\how.Final.video.md")]
    [InlineData(@"C:\v\how.nl.feature.md")]
    public void A_script_that_names_no_language_follows_none(string path)
    {
        Assert.Null(BddVideoTranslation.LanguageOf(path));
        Assert.Null(BddVideoTranslation.OriginalOf(path));
    }

    [Fact]
    public void A_translation_that_follows_its_original_has_nothing_to_say()
    {
        var problems = Check("""
            # Video: Hoe het werkt

            ## Slide: Welkom

            | Field | Value |
            | --- | --- |
            | Layout | Title |

            Dit is de app.

            ## Scene: Bouwen

            Scenario: Features/A.feature.md#A.1

            We bouwen hem.

            | Step | Say | Speed |
            | --- | --- | --- |
            | When I build | Nu wordt hij gebouwd. | 8x |
            | Then I see it | Daar is hij. | |

            Dat was alles.
            """);

        Assert.Empty(problems);
    }

    [Fact]
    public void A_missing_scene_a_missing_line_another_speed_and_a_line_left_in_the_original_are_said()
    {
        var problems = Check("""
            # Video: Hoe het werkt

            ## Slide: Welkom

            | Field | Value |
            | --- | --- |
            | Layout | Title |

            This is the app.

            ## Scene: Bouwen

            Scenario: Features/A.feature.md#A.1

            | Step | Say | Speed |
            | --- | --- | --- |
            | When I build | Nu wordt hij gebouwd. | 4x |
            | Then I press Save | Opslaan. | |

            Dat was alles.
            """);

        Assert.Contains(problems, problem => problem.Code == BddVideoTranslation.SameCode && problem.Message.Contains("opening line of 'Welkom'", StringComparison.Ordinal));
        Assert.Contains(problems, problem => problem.Code == BddVideoTranslation.LineCode && problem.Message.Contains("opening line of 'Bouwen' is not translated", StringComparison.Ordinal));
        Assert.Contains(problems, problem => problem.Code == BddVideoTranslation.LineCode && problem.Message.Contains("Speed of 'When I build'", StringComparison.Ordinal));
        Assert.Contains(problems, problem => problem.Code == BddVideoTranslation.LineCode && problem.Message.Contains("no row for the step 'Then I see it'", StringComparison.Ordinal));
        Assert.Contains(problems, problem => problem.Code == BddVideoTranslation.LineCode && problem.Message.Contains("'Then I press Save'", StringComparison.Ordinal));
    }

    [Fact]
    public void Another_scene_in_a_place_and_another_number_of_scenes_are_said()
    {
        var problems = Check("""
            # Video: Hoe het werkt

            ## Scene: Bouwen

            Scenario: Features/A.feature.md#A.1
            """);

        Assert.Contains(problems, problem => problem.Code == BddVideoTranslation.SceneCode && problem.Message.Contains("2 scenes and slides; this translation has 1", StringComparison.Ordinal));
        Assert.Contains(problems, problem => problem.Code == BddVideoTranslation.SceneCode && problem.Message.Contains("a Title slide", StringComparison.Ordinal));
    }

    [Fact]
    public void A_scripts_check_checks_it_against_its_original_when_the_original_is_beside_it()
    {
        var folder = Directory.CreateTempSubdirectory("bruinet-translation-").FullName;
        try
        {
            File.WriteAllText(Path.Combine(folder, "how.video.md"), "# Video: How\n\n## Slide: Welcome\n\n| Field | Value |\n| --- | --- |\n| Layout | Title |\n\nThis is the app.\n");
            var translation = "# Video: Hoe\n\n## Slide: Welkom\n\n| Field | Value |\n| --- | --- |\n| Layout | Title |\n";

            var check = BddVideoScriptCheck.Check(translation, Path.Combine(folder, "how.nl.video.md"));

            Assert.Contains(check.Diagnostics, diagnostic => diagnostic.Code == BddVideoTranslation.LineCode && diagnostic.Message.Contains("is not translated", StringComparison.Ordinal));
            Assert.DoesNotContain(BddVideoScriptCheck.Check(translation, Path.Combine(folder, "other.nl.video.md")).Diagnostics, diagnostic => diagnostic.Code.StartsWith("VID06", StringComparison.Ordinal));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    private static List<(string Code, string Message)> Check(string translation)
    {
        var problems = new List<(string, string)>();
        BddVideoTranslation.Check(
            BddVideoScriptParser.Parse(translation, @"C:\v\how.nl.video.md").Script!,
            BddVideoScriptParser.Parse(Original, @"C:\v\how.video.md").Script!,
            (_, code, message, _) => problems.Add((code, message)));
        return problems;
    }
}
