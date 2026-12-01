namespace Bruinet.Narrator.Tests;

/// <summary>
/// A suite's <c>video.settings.md</c>: the fields of a video script, for every script that does not say
/// otherwise. Found from the script's folder upward to the repository's root; the nearest file wins field by
/// field, a language's section wins in its file, and the script's own field wins over all of them.
/// </summary>
public sealed class BddVideoSettingsTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("bruinet-settings-").FullName;
    private readonly string _root;
    private readonly string _suite;
    private readonly string _scripts;

    public BddVideoSettingsTests()
    {
        _root = Path.Combine(_folder, "repo");
        _suite = Path.Combine(_root, "Suite");
        _scripts = Path.Combine(_suite, "VideoScripts");
        Directory.CreateDirectory(_scripts);
        Directory.CreateDirectory(Path.Combine(_root, ".git"));
    }

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void A_script_with_no_settings_file_is_read_as_before()
    {
        var script = Parse("how.video.md", "# Video: V").Script!;

        Assert.Empty(script.Settings);
        Assert.Null(script.Voice);
        Assert.Null(script.Look.Avatar);
    }

    [Fact]
    public void The_settings_give_the_voice_and_the_avatar_next_to_it_to_a_script_that_names_neither()
    {
        Settings(_suite, """
            # Video settings

            ## Narrator

            | Field | Value |
            | --- | --- |
            | Voice | azure-speech-service:en-US-Harper:MAI-Voice-2.1 |
            | Avatar | emma |
            | AvatarSize | 21 |

            ## Look

            | Field | Value |
            | --- | --- |
            | Touches | pointer |
            | Fade | 350 |
            | Beat | 450 |
            """);

        var parse = Parse("how.video.md", "# Video: V");

        Assert.Empty(parse.Diagnostics);
        var script = parse.Script!;
        Assert.Equal("azure-speech-service:en-US-Harper:MAI-Voice-2.1", script.Voice);
        Assert.Equal(new BddAvatar(null, BddAvatarPlace.BottomRight, 21) { Name = "emma" }, script.Look.Avatar);
        Assert.Equal(BddTouchMode.Pointer, script.Touches);
        Assert.Equal(TimeSpan.FromMilliseconds(350), script.Look.Fade);
        Assert.Equal(TimeSpan.FromMilliseconds(450), script.Beat);
        Assert.Equal(["Voice", "Avatar", "AvatarSize", "Touches", "Fade", "Beat"], script.Settings.Select(setting => setting.Field));
    }

    [Fact]
    public void The_scripts_own_field_wins_over_the_settings()
    {
        Settings(_suite, "| Field | Value |\n| --- | --- |\n| Voice | Zira |\n| Avatar | emma |\n| Fade | 350 |");

        var script = Parse("how.video.md", "# Video: V\n| Field | Value |\n| --- | --- |\n| Voice | David |\n| Avatar | off |").Script!;

        Assert.Equal("David", script.Voice);
        Assert.Null(script.Look.Avatar);
        Assert.Equal(TimeSpan.FromMilliseconds(350), script.Look.Fade);
    }

    [Fact]
    public void A_nearer_file_wins_over_a_further_one_field_by_field()
    {
        Settings(_root, "| Field | Value |\n| --- | --- |\n| Voice | Zira |\n| Avatar | bruin |\n| Fade | 200 |");
        Settings(_suite, "| Field | Value |\n| --- | --- |\n| Avatar | finn |");
        Settings(_folder, "| Field | Value |\n| --- | --- |\n| Fade | 900 |\n| Focus | on |");

        var script = Parse("how.video.md", "# Video: V").Script!;

        Assert.Equal([Path.Combine(_suite, "video.settings.md"), Path.Combine(_root, "video.settings.md")], BddVideoSettings.Files(Path.Combine(_scripts, "how.video.md")));
        Assert.Equal("Zira", script.Voice);
        Assert.Equal("finn", script.Look.Avatar!.Name);

        // The file above the repository's root is not read.
        Assert.Equal(TimeSpan.FromMilliseconds(200), script.Look.Fade);
        Assert.False(script.Look.Focus);
    }

    [Fact]
    public void A_languages_section_is_for_a_script_in_that_language_only()
    {
        Settings(_suite, """
            | Field | Value |
            | --- | --- |
            | Voice | azure-speech-service:en-US-Harper:MAI-Voice-2.1 |
            | Avatar | emma |

            ## Language: NL

            | Field | Value |
            | --- | --- |
            | Voice | azure-speech-service:nl-NL-MaartenNeural |
            | Avatar | finn |
            """);

        var english = Parse("how.video.md", "# Video: V").Script!;
        var dutch = Parse("how.nl.video.md", "# Video: V").Script!;

        Assert.Equal(("azure-speech-service:en-US-Harper:MAI-Voice-2.1", "emma"), (english.Voice, english.Look.Avatar!.Name));
        Assert.Equal(("azure-speech-service:nl-NL-MaartenNeural", "finn"), (dutch.Voice, dutch.Look.Avatar!.Name));
    }

    [Fact]
    public void A_wrong_value_in_the_settings_is_the_scripts_error_at_the_settings_line()
    {
        var file = Settings(_suite, "| Field | Value |\n| --- | --- |\n| Fade | slowly |\n| Avatar | nobody |\n| Colour | red |");

        var parse = Parse("how.video.md", "# Video: V");

        Assert.Equal(
            [(BddVideoScriptParser.BadValueCode, file, 3), (BddVideoScriptParser.BadValueCode, file, 4), (BddVideoScriptParser.UnknownFieldCode, file, 5)],
            parse.Diagnostics.Select(diagnostic => (diagnostic.Code, diagnostic.Location!.FilePath, diagnostic.Location.LineNumber)));
        Assert.All(parse.Diagnostics, diagnostic => Assert.StartsWith("video.settings.md: ", diagnostic.Message, StringComparison.Ordinal));
        Assert.Contains("bruin, emma, finn", parse.Diagnostics[1].Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_file_the_settings_name_is_found_beside_the_settings_and_an_avatar_from_there_upward()
    {
        File.WriteAllBytes(Path.Combine(_suite, "bed.mp3"), [1]);
        Directory.CreateDirectory(Path.Combine(_root, "avatars", "robin"));
        File.WriteAllText(Path.Combine(_root, "avatars", "robin", "avatar.html"), "<html></html>");
        Settings(_suite, "| Field | Value |\n| --- | --- |\n| Music | bed.mp3 |\n| Avatar | robin |");

        var parse = Parse("how.video.md", "# Video: V");

        Assert.Empty(parse.Diagnostics);
        Assert.Equal(Path.Combine(_suite, "bed.mp3"), parse.Script!.Look.Music);
        Assert.Equal(Path.Combine(_root, "avatars", "robin", "avatar.html"), parse.Script.Look.Avatar!.Page);
    }

    [Fact]
    public void A_voice_the_avatar_does_not_go_with_is_a_warning_wherever_the_two_were_set()
    {
        Settings(_suite, "| Field | Value |\n| --- | --- |\n| Avatar | finn |");

        var wrong = Parse("how.video.md", "# Video: V\n| Field | Value |\n| --- | --- |\n| Voice | azure-speech-service:en-US-Harper:MAI-Voice-2.1 |");
        var right = Parse("how.video.md", "# Video: V\n| Field | Value |\n| --- | --- |\n| Voice | azure-speech-service:en-US-AndrewMultilingualNeural |");
        var none = Parse("how.video.md", "# Video: V");

        var warning = Assert.Single(wrong.Diagnostics);
        Assert.Equal((BddVideoScriptParser.AvatarVoiceCode, BddDiagnosticSeverity.Warning), (warning.Code, warning.Severity));
        Assert.Contains("'finn' goes with", warning.Message, StringComparison.Ordinal);
        Assert.Empty(right.Diagnostics);
        Assert.Empty(none.Diagnostics);
    }

    [Fact]
    public void A_field_is_set_in_a_settings_files_text_where_it_is_or_added_to_its_first_table()
    {
        var made = BddVideoSettings.With(string.Empty, "Avatar", "emma");
        Assert.Equal("# Video settings\n\n## Narrator\n\n| Field | Value |\n| --- | --- |\n| Avatar | emma |\n", made);

        var changed = BddVideoSettings.With("| Field | Value |\n| --- | --- |\n| Voice | Zira |\n| avatar | bruin |\n\n## Language: nl\n\n| Field | Value |\n| --- | --- |\n| Avatar | finn |\n", "Avatar", "emma");
        Assert.Equal("| Field | Value |\n| --- | --- |\n| Voice | Zira |\n| Avatar | emma |\n\n## Language: nl\n\n| Field | Value |\n| --- | --- |\n| Avatar | finn |\n", changed);

        var added = BddVideoSettings.With("# Video settings\r\n\r\n| Field | Value |\r\n| --- | --- |\r\n| Voice | Zira |\r\n", "Avatar", "finn");
        Assert.Equal("# Video settings\r\n\r\n| Field | Value |\r\n| --- | --- |\r\n| Voice | Zira |\r\n| Avatar | finn |\r\n", added);

        var before = BddVideoSettings.With("# Video settings\n\n## Language: nl\n\n| Field | Value |\n| --- | --- |\n| Voice | Fenna |\n", "Avatar", "emma");
        Assert.Equal(("Avatar", "emma", (string?)null), BddVideoSettings.Read(before, "f").Select(field => (field.Field, field.Value, field.Language)).First());
        Assert.Equal(("Voice", "Fenna", "nl"), BddVideoSettings.Read(before, "f").Select(field => (field.Field, field.Value, field.Language)).Last());
    }

    private BddVideoScriptParse Parse(string name, string text) => BddVideoScriptParser.Parse(text, Path.Combine(_scripts, name));

    private static string Settings(string folder, string text)
    {
        var file = Path.Combine(folder, BddVideoSettings.FileName);
        File.WriteAllText(file, text);
        return file;
    }
}
