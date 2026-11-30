namespace Bruinet.Narrator.Tests;

/// <summary>
/// A slide that moves: <c>Motion | on</c> brings a layout's parts in one after the other, and
/// <c>Layout | Html</c> takes a page of the suite's own. Both are drawn frame by frame.
/// </summary>
public sealed class BddMovingSlideTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("bruinet-moving-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void Motion_is_read_and_adds_the_stylesheet_that_brings_the_parts_in()
    {
        var still = Slide("""
            ## Slide: Statuses

            | Field | Value |
            | --- | --- |
            | Layout | Text |

            - Open
            - Done
            """);
        var moving = Slide("""
            ## Slide: Statuses

            | Field | Value |
            | --- | --- |
            | Layout | Text |
            | Motion | on |

            - Open
            - Done
            """);

        Assert.False(still.Moves);
        Assert.True(moving.Motion && moving.Moves);
        Assert.DoesNotContain("bruinet-rise", BddSlideScenes.Page(still, _folder), StringComparison.Ordinal);
        Assert.Contains("@keyframes bruinet-rise", BddSlideScenes.Page(moving, _folder), StringComparison.Ordinal);
    }

    [Fact]
    public void A_slide_that_starts_to_move_is_another_slide_to_keep()
    {
        var scene = new BddVideoScene("Statuses", null, null, null, [], 1, 1) { Slide = new BddVideoSlide("Statuses", BddSlideLayout.Title) };
        var moving = scene with { Slide = scene.Slide with { Motion = true } };

        Assert.NotEqual(Hash(scene), Hash(moving));

        string Hash(BddVideoScene slide) => BddSlideScenes.Hash(slide, _folder, null, TimeSpan.FromMilliseconds(600));
    }

    [Fact]
    public void A_page_of_the_suites_own_is_taken_as_it_is_with_its_folder_and_what_the_slide_says()
    {
        Directory.CreateDirectory(Path.Combine(_folder, "pages"));
        File.WriteAllText(Path.Combine(_folder, "pages", "intro.html"), "<!DOCTYPE html><html><head><title>x</title></head><body><img src=\"logo.png\"></body></html>");
        var slide = Slide("""
            ## Slide: Hello </script> there

            | Field | Value |
            | --- | --- |
            | Layout | Html |
            | Page | pages/intro.html |
            | Subtitle | Made of text |

            - One
            """);

        var page = BddSlideScenes.Page(slide, _folder);

        Assert.True(slide.Moves);
        Assert.Contains("<head><base href=\"" + new Uri(Path.Combine(_folder, "pages") + Path.DirectorySeparatorChar).AbsoluteUri + "\">", page, StringComparison.Ordinal);
        Assert.Contains("window.bruinetSlide = {\"title\":\"Hello ", page, StringComparison.Ordinal);
        Assert.Contains("\"subtitle\":\"Made of text\"", page, StringComparison.Ordinal);
        Assert.Contains("\"lines\":[\"One\"]", page, StringComparison.Ordinal);
        Assert.Contains("<img src=\"logo.png\">", page, StringComparison.Ordinal);

        // What the slide says cannot end the script it is handed in.
        Assert.Equal(1, page.Split("</script>").Length - 1);
    }

    [Fact]
    public void An_Html_slide_needs_its_page_and_the_page_must_be_there()
    {
        var none = Problems("""
            ## Slide: Intro

            | Field | Value |
            | --- | --- |
            | Layout | Html |
            """);
        var missing = Problems("""
            ## Slide: Intro

            | Field | Value |
            | --- | --- |
            | Layout | Html |
            | Page | nowhere.html |
            """);

        Assert.Contains(none, problem => problem.Code == BddSlideCheck.MissingPartCode && problem.Message.Contains("a Page", StringComparison.Ordinal));
        Assert.Contains(missing, problem => problem.Code == BddSlideCheck.NoImageCode && problem.Message.Contains("nowhere.html", StringComparison.Ordinal));
    }

    [Fact]
    public void A_moving_slides_frames_become_its_video_at_its_own_rate()
    {
        var arguments = BddSlideScenes.FrameArguments(@"C:\scene\frames\frame-%05d.png", @"C:\scene\video.mp4");

        Assert.Equal(["-framerate", "30", "-i", @"C:\scene\frames\frame-%05d.png"], arguments.Take(4));
        Assert.Contains(arguments, argument => argument.StartsWith("scale=1920:1080", StringComparison.Ordinal));
    }

    [Fact]
    public void Motion_that_is_neither_on_nor_off_is_an_error()
    {
        var parse = BddVideoScriptParser.Parse("# Video: V\n\n## Slide: S\n\n| Field | Value |\n| --- | --- |\n| Layout | Title |\n| Motion | fast |\n", Path.Combine(_folder, "x.video.md"));

        Assert.Contains(parse.Diagnostics, diagnostic => diagnostic.Code == BddVideoScriptParser.BadValueCode && diagnostic.Message.Contains("'fast'", StringComparison.Ordinal));
    }

    private BddVideoSlide Slide(string section)
        => BddVideoScriptParser.Parse("# Video: V\n\n" + section, Path.Combine(_folder, "x.video.md")).Script!.Scenes[0].Slide!;

    private List<(string Code, string Message)> Problems(string section)
    {
        var problems = new List<(string, string)>();
        var slide = Slide(section);
        BddSlideCheck.Check(slide, 3, _folder, (_, code, message, _) => problems.Add((code, message)));
        return problems;
    }
}
