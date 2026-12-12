using Bruinet.Recording;

namespace Bruinet.Narrator.Tests;

/// <summary>The storyboard beside the script: its list of shots and a page per shot, each named by its letter and title, written again and never kept by hand.</summary>
public sealed class BddShotPagesTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("bruinet-shots-").FullName;
    private readonly string _folder;
    private readonly string _script;

    public BddShotPagesTests()
    {
        File.WriteAllText(Path.Combine(_root, "bdd.config.md"), "# UAT Config\n");
        Directory.CreateDirectory(Path.Combine(_root, "Features"));
        File.WriteAllText(Path.Combine(_root, "Features", "shop.feature.md"), """
            # Feature: Shop

            ## Scenario: Opening

            ```gherkin
            Given I am on the list
            When I tap Sync
            ```

            ## Scenario: Adding

            ```gherkin
            Given I am on the list
            ```
            """);
        _folder = Directory.CreateDirectory(Path.Combine(_root, "VideoScripts", "demo")).FullName;
        _script = Path.Combine(_folder, "demo.video.md");
        File.WriteAllBytes(Path.Combine(Directory.CreateDirectory(Path.Combine(_folder, "pictures")).FullName, "shop.png"), [1]);
        File.WriteAllText(_script, Script("Nobody dares to switch"));
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void A_shot_has_a_letter_and_a_name_that_sort_in_the_videos_order()
    {
        Assert.Equal(["a", "z", "za", "zb", "zz", "zza"], new[] { 0, 25, 26, 27, 51, 52 }.Select(BddShotPages.Letter));
        Assert.Equal("030b-nobody-dares-to-switch.md", BddShotPages.FileName(1, "Nobody dares to switch!"));
        Assert.Equal("030a-cafe-een-2-0.md", BddShotPages.FileName(0, "Café: één 2.0"));
        Assert.Equal("030za-shot.md", BddShotPages.FileName(26, "???"));
        Assert.True(BddShotPages.FileName(0, new string('x', 200)).Length <= "030a-.md".Length + 60);
    }

    [Fact]
    public async Task Every_part_gets_one_page_with_its_picture_its_words_and_its_neighbours()
    {
        await KeepSceneAsync(2);
        var drawer = new Drawer();

        var shots = await BddShotPages.WriteAsync(new BddShotRequest(_script, drawer));

        Assert.Equal(["030a-a-shop-on-web-forms.md", "030b-the-shop.md", "030c-nobody-dares-to-switch.md", "030d-not-recorded.md"], shots.Written.Select(page => Path.GetFileName(page.Path)));
        Assert.Equal(["slide", "recording", "slide", "card"], shots.Written.Select(page => page.Picture));
        Assert.Empty(shots.Removed);
        // Nothing but the storyboard, the pages and their pictures is written beside the script, and nothing is asked
        // of a voice: the slides and the card are drawn small.
        Assert.Equal(["030-Storyboard.md", "030a-a-shop-on-web-forms.md", "030b-the-shop.md", "030c-nobody-dares-to-switch.md", "030d-not-recorded.md", "demo.video.md", "pictures", "shots"], Directory.GetFileSystemEntries(_folder).Select(Path.GetFileName).Order(StringComparer.Ordinal));
        Assert.Equal(["030a-a-shop-on-web-forms.jpg", "030b-the-shop.jpg", "030c-nobody-dares-to-switch.jpg", "030d-not-recorded.jpg"], Directory.GetFiles(Path.Combine(_folder, "shots")).Select(Path.GetFileName).Order(StringComparer.Ordinal));
        Assert.Equal(3, drawer.Drawn);
        Assert.All(drawer.Sizes, size => Assert.Equal((BddSlideScenes.DraftWidth, BddSlideScenes.DraftHeight), size));

        var first = File.ReadAllText(shots.Written[0].Path);
        Assert.StartsWith(BddShotPages.Marker + " from demo.video.md. Do not edit", first, StringComparison.Ordinal);
        Assert.Contains("\n# a. A shop on Web Forms\n", first, StringComparison.Ordinal);
        Assert.Contains("Shot a of 4 · [All shots](./030-Storyboard.md) · [Next: b. The shop](./030b-the-shop.md)\n", first, StringComparison.Ordinal);
        Assert.Contains("![a](./shots/030a-a-shop-on-web-forms.jpg)", first, StringComparison.Ordinal);
        Assert.Contains("| Heard | Your app works and pays the bills. |", first, StringComparison.Ordinal);
        Assert.Contains("| Made | Title, drawn |", first, StringComparison.Ordinal);
        Assert.Contains("| Seconds | ", first, StringComparison.Ordinal);
        Assert.Contains("(about, from its words) |", first, StringComparison.Ordinal);
        // Its only field is its layout, which Made says: no table of fields.
        Assert.DoesNotContain("## Made with", first, StringComparison.Ordinal);

        var scene = File.ReadAllText(shots.Written[1].Path);
        Assert.Contains("[Previous: a. A shop on Web Forms](./030a-a-shop-on-web-forms.md) · [Next: c. Nobody dares to switch](./030c-nobody-dares-to-switch.md)", scene, StringComparison.Ordinal);
        Assert.Contains("| Heard | Here it is. You tap Sync. And it is done. |", scene, StringComparison.Ordinal);
        Assert.Contains("| Made | Scene, real: the recorded scene |", scene, StringComparison.Ordinal);
        Assert.Contains("| Scenario | Features/shop.feature.md#Opening |", scene, StringComparison.Ordinal);
        Assert.Contains("## Steps\n\n1. When I tap Sync\n", scene, StringComparison.Ordinal);
        Assert.Contains("at least, from its words", scene, StringComparison.Ordinal);

        var last = File.ReadAllText(shots.Written[3].Path);
        Assert.Contains("| Made | Scene, real, not recorded yet: a card stands in |", last, StringComparison.Ordinal);
        Assert.Contains("[Previous: c. Nobody dares to switch](./030c-nobody-dares-to-switch.md)\n", last, StringComparison.Ordinal);
        Assert.Contains("| Heard | *Nothing is said.* |", last, StringComparison.Ordinal);
        Assert.Contains("| Image | pictures/shop.png |", File.ReadAllText(shots.Written[2].Path), StringComparison.Ordinal);

        // The storyboard: a new one has a head, and the list of every shot in order, each a link to its page.
        var all = File.ReadAllText(shots.Index!);
        Assert.StartsWith("# Storyboard: Demo\n", all, StringComparison.Ordinal);
        Assert.Contains(BddShotPages.ListStart + "\n## The shots\n\n4 shots, ", all, StringComparison.Ordinal);
        Assert.Contains("; 2 real, 2 drawn. No words file (020) was found", all, StringComparison.Ordinal);
        Assert.Equal(4, all.Split("\n#### [").Length - 1);
        Assert.True(all.IndexOf("(./030a-a-shop-on-web-forms.md)", StringComparison.Ordinal) < all.IndexOf("(./030d-not-recorded.md)", StringComparison.Ordinal));
        Assert.Contains("![b](./shots/030b-the-shop.jpg)", all, StringComparison.Ordinal);
        Assert.EndsWith(BddShotPages.ListEnd + "\n", all, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_acts_and_beats_come_from_the_words_and_a_beat_no_part_says_is_a_warning()
    {
        File.WriteAllText(Path.Combine(_folder, "020-Script.md"), """
            # Script: Demo

            ## The problem (0:10)

            ### 1. The shop (4 s, 9 of 9 words)

            **Says:** what is there.

            > Your app works and
            > pays the bills.

            ## The turn (0:20)

            ### 2a. Here (2 s)

            > Here it is.

            ### 2b. Done (2 s)

            > And it is done.

            ### 3. Gone (2 s)

            > Words nobody says.
            """);

        var shots = await BddShotPages.WriteAsync(new BddShotRequest(_script, new Drawer()));

        var all = File.ReadAllText(shots.Index!);
        Assert.Contains("The acts and beats are those of [020-Script.md](./020-Script.md).", all, StringComparison.Ordinal);
        Assert.Contains("\n### The problem (0:10)\n\n#### [a. A shop on Web Forms](./030a-a-shop-on-web-forms.md) · beat 1 · ", all, StringComparison.Ordinal);
        Assert.Contains("\n### The turn (0:20)\n\n#### [b. The shop](./030b-the-shop.md) · beats 2a, 2b · ", all, StringComparison.Ordinal);
        // A part that says no beat's words is in the act before it.
        Assert.Contains("#### [c. Nobody dares to switch](./030c-nobody-dares-to-switch.md) · ", all, StringComparison.Ordinal);
        Assert.Contains("| Act | The turn (0:20) |", File.ReadAllText(shots.Written[2].Path), StringComparison.Ordinal);
        Assert.Contains("| Act | The turn (0:20), beats 2a, 2b |", File.ReadAllText(shots.Written[1].Path), StringComparison.Ordinal);
        Assert.Equal("Beat 3 of 020-Script.md ('Gone') is said in no part: its words differ from the maker's file.", Assert.Single(shots.Warnings));
    }

    [Fact]
    public async Task A_beat_spread_over_two_parts_is_in_both_and_a_note_of_what_is_on_screen_is_passed_over()
    {
        // The older form of the words: numbered beats at the second level, plain lines, no acts.
        File.WriteAllText(Path.Combine(_folder, "020-Script.md"), """
            # Script: Demo

            ## 1. The shop (6 s)

            On screen: "A shop."

            Your app works and pays the bills. Here it is.

            ## 2. Nobody (2 s)

            Nobody dares.
            """);

        var shots = await BddShotPages.WriteAsync(new BddShotRequest(_script, new Drawer()));

        var all = File.ReadAllText(shots.Index!);
        Assert.Contains("#### [a. A shop on Web Forms](./030a-a-shop-on-web-forms.md) · beat 1 · ", all, StringComparison.Ordinal);
        Assert.Contains("#### [b. The shop](./030b-the-shop.md) · beat 1 · ", all, StringComparison.Ordinal);
        Assert.Contains("#### [c. Nobody dares to switch](./030c-nobody-dares-to-switch.md) · beat 2 · ", all, StringComparison.Ordinal);
        Assert.DoesNotContain("\n### ", all, StringComparison.Ordinal);
        Assert.Empty(shots.Warnings);
    }

    [Fact]
    public async Task The_list_is_written_between_its_marks_and_the_storyboards_own_lines_are_kept()
    {
        var storyboard = Path.Combine(_folder, "030-Storyboard.md");
        File.WriteAllText(storyboard, $"# Storyboard: Mine\n\nMy head.\n\n{BddShotPages.ListStart}\nold list\n{BddShotPages.ListEnd}\n\n## Questions\n\nMine too.\n");

        var shots = await BddShotPages.WriteAsync(new BddShotRequest(_script, new Drawer()));

        var all = File.ReadAllText(storyboard);
        Assert.StartsWith("# Storyboard: Mine\n\nMy head.\n\n" + BddShotPages.ListStart + "\n## The shots\n", all, StringComparison.Ordinal);
        Assert.EndsWith(BddShotPages.ListEnd + "\n\n## Questions\n\nMine too.\n", all, StringComparison.Ordinal);
        Assert.DoesNotContain("old list", all, StringComparison.Ordinal);
        Assert.Empty(shots.Warnings);

        // A storyboard with no marks gets the list at its end, and says so.
        File.WriteAllText(storyboard, "# Storyboard: Mine\n");
        var again = await BddShotPages.WriteAsync(new BddShotRequest(_script, new Drawer()));
        Assert.StartsWith("# Storyboard: Mine\n\n" + BddShotPages.ListStart, File.ReadAllText(storyboard), StringComparison.Ordinal);
        Assert.Contains(again.Warnings, warning => warning.StartsWith("030-Storyboard.md had no list of shots", StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_page_says_what_is_seen_which_claims_it_shows_and_what_it_is_made_with()
    {
        File.WriteAllText(Path.Combine(_folder, "010-Brief.md"), "# Brief\n\n| Field | Value |\n| --- | --- |\n| Viewer | An owner |\n\n## Claims\n\n| # | Claim | Where it is shown |\n| --- | --- | --- |\n| 4 | A rule is written before the code | |\n| 7 | Both apps answer the same | |\n");
        File.WriteAllText(_script, Script("Nobody dares to switch")
            .Replace("| Layout | Title |", "| Layout | Title |\n| Seen | The shop's <first> page, in grey |\n| Claim | 4, 9 |", StringComparison.Ordinal)
            .Replace("Scenario: Features/shop.feature.md#Opening", "Scenario: Features/shop.feature.md#Opening\nSeen: The list | a tap on Sync\nClaim: 7\nLabel: The old app", StringComparison.Ordinal));

        var shots = await BddShotPages.WriteAsync(new BddShotRequest(_script, new Drawer()));

        var slide = File.ReadAllText(shots.Written[0].Path);
        // A bar does not end the cell, and an angle bracket is not read as HTML.
        Assert.Contains("| Seen | The shop's \\<first> page, in grey |", slide, StringComparison.Ordinal);
        Assert.Contains("| Shows | claim 4: A rule is written before the code; claim 9: which the brief does not have |", slide, StringComparison.Ordinal);
        // What the page shows in rows of its own is not said again under Made with.
        Assert.DoesNotContain("| Claim |", slide, StringComparison.Ordinal);
        Assert.DoesNotContain("| Layout |", slide, StringComparison.Ordinal);

        var scene = File.ReadAllText(shots.Written[1].Path);
        Assert.Contains("| Seen | The list \\| a tap on Sync |", scene, StringComparison.Ordinal);
        Assert.Contains("| Shows | claim 7: Both apps answer the same |", scene, StringComparison.Ordinal);
        Assert.Contains("| Label | The old app |", scene, StringComparison.Ordinal);
        // Seen is a row of its own, once, not a field under Made with.
        Assert.Equal(2, scene.Split("| Seen |").Length);
    }

    [Fact]
    public async Task A_part_is_real_when_it_reads_what_is_there_and_drawn_when_it_is_made_for_the_video()
    {
        File.WriteAllText(Path.Combine(_folder, "notes.md"), "# Notes\n\nOne line.\n");
        File.WriteAllText(_script, Script("Nobody dares to switch") + """


            ## Slide: A file

            | Field | Value |
            | --- | --- |
            | Layout | File |
            | Source | notes.md |

            The notes.

            ## Slide: A run

            | Field | Value |
            | --- | --- |
            | Layout | Terminal |
            | Run | dotnet --version |

            It runs.
            """);

        var shots = await BddShotPages.WriteAsync(new BddShotRequest(_script, new Drawer()));

        Assert.Contains("| Made | Image, drawn |", File.ReadAllText(shots.Written[2].Path), StringComparison.Ordinal);
        Assert.Contains("| Made | File, real: read from notes.md |", File.ReadAllText(shots.Written[4].Path), StringComparison.Ordinal);
        Assert.Contains("| Made | Terminal, real: run when the video is made, `dotnet --version` |", File.ReadAllText(shots.Written[5].Path), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_part_that_cannot_be_made_yet_has_its_page_and_says_what_it_lacks()
    {
        File.WriteAllText(_script, Script("Nobody dares to switch").Replace("pictures/shop.png", "pictures/later.png", StringComparison.Ordinal).Replace("#Adding", "#Not written yet", StringComparison.Ordinal));

        var shots = await BddShotPages.WriteAsync(new BddShotRequest(_script, new Drawer()));

        Assert.Equal(["slide", "card", "not made", "not made"], shots.Written.Select(page => page.Picture));
        var page = File.ReadAllText(shots.Written[2].Path);
        Assert.Contains("*Not made yet: see below.*", page, StringComparison.Ordinal);
        Assert.Contains("| Not made yet | ", page, StringComparison.Ordinal);
        Assert.Contains("later.png", page, StringComparison.Ordinal);
        Assert.Contains("| Heard | Nobody dares. |", page, StringComparison.Ordinal);
        Assert.Contains(shots.Warnings, warning => warning.StartsWith("'Nobody dares to switch' is not made yet: ", StringComparison.Ordinal));
        Assert.False(File.Exists(Path.Combine(_folder, "shots", "030c-nobody-dares-to-switch.jpg")));
    }

    [Fact]
    public async Task A_link_in_a_document_of_the_folder_to_a_page_that_is_gone_is_a_warning()
    {
        File.WriteAllText(Path.Combine(_folder, "README.md"), "| a | [A shop](./030a-a-shop-on-web-forms.md) |\n| c | [Nobody](030c-nobody-dared.md) |\n| old | [All](./040-shots.html) |\n");

        var shots = await BddShotPages.WriteAsync(new BddShotRequest(_script, new Drawer()));

        Assert.Equal(
            ["README.md links to 030c-nobody-dared.md, which is no shot's page now: the shot was renamed, moved or joined.", "README.md links to 040-shots.html, which is no shot's page now: the shot was renamed, moved or joined."],
            shots.Warnings);
    }

    [Fact]
    public async Task Written_again_a_page_and_picture_of_a_part_that_is_gone_are_removed_and_a_page_a_person_wrote_is_kept()
    {
        var drawer = new Drawer();
        await BddShotPages.WriteAsync(new BddShotRequest(_script, drawer));
        var mine = Path.Combine(_folder, "030y-my-own-notes.md");
        File.WriteAllText(mine, "# Mine\n");
        var old = Path.Combine(_folder, "040a-a-shop-on-web-forms.html");
        File.WriteAllText(old, BddShotPages.Marker + " from demo.video.md. -->\n<!DOCTYPE html>");
        File.WriteAllText(_script, Script("Nobody dares"));

        var again = await BddShotPages.WriteAsync(new BddShotRequest(_script, drawer));

        Assert.Equal([Path.Combine(_folder, "030c-nobody-dares-to-switch.md"), old, Path.Combine(_folder, "shots", "030c-nobody-dares-to-switch.jpg")], again.Removed);
        Assert.All(again.Removed, file => Assert.False(File.Exists(file)));
        Assert.True(File.Exists(Path.Combine(_folder, "030c-nobody-dares.md")));
        Assert.True(File.Exists(Path.Combine(_folder, "shots", "030c-nobody-dares.jpg")));
        Assert.True(File.Exists(mine));
        Assert.Equal(4, again.Written.Count);
    }

    [Fact]
    public async Task A_recordings_picture_is_kept_on_a_machine_without_the_recording_and_a_card_is_drawn_again()
    {
        await KeepSceneAsync(2);
        await BddShotPages.WriteAsync(new BddShotRequest(_script, new Drawer()));
        var recorded = Path.Combine(_folder, "shots", "030b-the-shop.jpg");
        var card = Path.Combine(_folder, "shots", "030d-not-recorded.jpg");
        var (recordedBytes, cardBytes) = (File.ReadAllBytes(recorded), File.ReadAllBytes(card));
        File.WriteAllBytes(card, [1, 2, 3]);
        Directory.Delete(BddRecordings.OutputFolder(_script)!, recursive: true);

        var again = await BddShotPages.WriteAsync(new BddShotRequest(_script, new Drawer()));

        Assert.Equal(["slide", "earlier", "slide", "card"], again.Written.Select(page => page.Picture));
        Assert.Equal(recordedBytes, File.ReadAllBytes(recorded));
        Assert.Contains("| Made | Scene, real: the recorded scene; the picture is an earlier run's, as the recording is not on this machine |", File.ReadAllText(again.Written[1].Path), StringComparison.Ordinal);
        // A card's page says it stood in, so a card is drawn again, never kept as if it were a recording.
        Assert.Equal(cardBytes, File.ReadAllBytes(card));
    }

    [Fact]
    public async Task A_file_whose_content_is_the_same_is_not_written_again()
    {
        var shots = await BddShotPages.WriteAsync(new BddShotRequest(_script, new Drawer()));
        var files = shots.Written.Select(page => page.Path).Append(shots.Index!).Concat(Directory.GetFiles(Path.Combine(_folder, "shots"))).ToList();
        var longAgo = new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        files.ForEach(file => File.SetLastWriteTimeUtc(file, longAgo));

        await BddShotPages.WriteAsync(new BddShotRequest(_script, new Drawer()));

        Assert.All(files, file => Assert.Equal(longAgo, File.GetLastWriteTimeUtc(file)));
    }

    [Fact]
    public async Task The_seconds_are_the_made_videos_when_it_has_the_scripts_parts()
    {
        var output = Directory.CreateDirectory(BddRecordings.OutputFolder(_script)!).FullName;
        File.WriteAllBytes(Path.Combine(output, "demo.mp4"), [0]);
        var names = new[] { "A shop on Web Forms", "The shop", "Nobody dares to switch", "Not recorded" };
        new BddVideoTimeline("Demo", [.. names.Select((name, index) => new BddSceneTimeline(index + 1, name, null, "video.mp4", 11 + index, BddStepResultStatus.Passed, [], [], []))]).Save(Path.Combine(output, "demo.timeline.json"));

        var shots = await BddShotPages.WriteAsync(new BddShotRequest(_script, new Drawer()));

        Assert.Contains("| Seconds | 13 (in the made video) |", File.ReadAllText(shots.Written[2].Path), StringComparison.Ordinal);
        Assert.Contains("4 shots, 0:50 (in the made video)", File.ReadAllText(shots.Index!), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_script_with_errors_writes_no_page()
    {
        File.WriteAllText(_script, "# Video: Demo\n\n## Slide: S\n\n| Field | Value |\n| --- | --- |\n| Layout | Nothing |\n");

        var thrown = await Assert.ThrowsAsync<InvalidOperationException>(() => BddShotPages.WriteAsync(new BddShotRequest(_script, new Drawer())));

        Assert.Contains("has errors", thrown.Message, StringComparison.Ordinal);
        Assert.Equal(["demo.video.md"], Directory.GetFiles(_folder, "*.md").Select(Path.GetFileName));
    }

    private static string Script(string third) => $"""
        # Video: Demo

        ## Slide: A shop on Web Forms

        | Field | Value |
        | --- | --- |
        | Layout | Title |

        Your app works and <emphasis>pays</emphasis> the bills.

        ## Scene: The shop

        Scenario: Features/shop.feature.md#Opening

        Here it is.

        | Step | Say |
        | --- | --- |
        | When I tap Sync | You tap Sync. |

        And it is done.

        ## Slide: {third}

        | Field | Value |
        | --- | --- |
        | Layout | Image |
        | Image | pictures/shop.png |

        Nobody dares.

        ## Scene: Not recorded

        Scenario: Features/shop.feature.md#Adding
        """;

    // A scene's kept recording, where a script under VideoScripts keeps it: a second of one colour.
    private async Task KeepSceneAsync(int number)
    {
        var folder = Directory.CreateDirectory(BddKeptScenes.SceneFolder(BddKeptScenes.Folder(BddRecordings.OutputFolder(_script)!, _script), number)).FullName;
        await Ffmpeg.RunAsync(["-y", "-v", "error", "-f", "lavfi", "-i", "color=c=red:s=320x180:d=1", "-pix_fmt", "yuv420p", Path.Combine(folder, "video.mp4")]);
        new BddSceneTimeline(number, "The shop", "Features/shop.feature.md#Opening", "video.mp4", 1, BddStepResultStatus.Passed, [], [], []).Save(Path.Combine(folder, BddSceneTimeline.FileName));
    }

    private sealed class Drawer : ISlideRenderer
    {
        public int Drawn => Sizes.Count;

        public List<(int Width, int Height)> Sizes { get; } = [];

        public Task RenderAsync(string htmlPath, string pngPath, int width, int height, CancellationToken cancellationToken = default)
        {
            Sizes.Add((width, height));
            return Ffmpeg.RunAsync(["-y", "-v", "error", "-f", "lavfi", "-i", $"color=c=gray:s={width}x{height}", "-frames:v", "1", pngPath], cancellationToken);
        }
    }
}
