using System.Net;
using Bruinet.Bdd.Workspace;
using Xunit;

namespace Bruinet.Bdd.Preview.Tests;

/// <summary>The preview of a video script shows what is said as the captions will: no tags, and a mark where a line has SSML.</summary>
public sealed class BddPreviewMarkupTests : IDisposable
{
    private readonly string _suite = Directory.CreateTempSubdirectory("bruinet-preview-markup-").FullName;

    public void Dispose() => Directory.Delete(_suite, recursive: true);

    [Fact]
    public void ALineWithMarkup_ShowsItsWordsOnly_WithAMarkNamingItsElements()
    {
        File.WriteAllText(Path.Combine(_suite, "bdd.config.md"), "# UAT Config\n");
        Directory.CreateDirectory(Path.Combine(_suite, "Features"));
        File.WriteAllText(Path.Combine(_suite, "Features", "A.feature.md"), "# Feature: A\n\n## Scenario: A.1 Opens\n\n```gherkin\nWhen I tap Sync\n```\n");
        var path = Path.Combine(_suite, "Features", "v.video.md");
        File.WriteAllText(path, "# Video: V\n\n## Scene: S\nScenario: Features/A.feature.md#A.1-Opens\n\nWelcome to <sub alias=\"Brew-ee-net\">Bruinet</sub>.\n\n| Step | Say |\n| --- | --- |\n| When I tap Sync | Tap it.<break time=\"400ms\"/> Done. |\n");

        var html = WebUtility.HtmlDecode(BddPreview.Render(File.ReadAllText(path), path).Html);

        Assert.Contains("<span class=\"uat-video-say\">Tap it. Done. <span class=\"uat-video-markup\" title=\"SSML: break\">SSML</span></span>", html);
        Assert.Contains("Welcome to Bruinet. <span class=\"uat-video-markup\" title=\"SSML: sub\">SSML</span>", html);
        Assert.DoesNotContain("&lt;break", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<break", html, StringComparison.Ordinal);
    }

    [Fact]
    public void AMadeVideo_IsATimelineAboveTheParts_AndEachPartShowsItsPictureAndLength()
    {
        File.WriteAllText(Path.Combine(_suite, "bdd.config.md"), "# UAT Config\n");
        var path = Path.Combine(_suite, "v.video.md");
        File.WriteAllText(path, "# Video: V\n\n## Slide: Hello\n\n| Field | Value |\n| --- | --- |\n| Layout | Title |\n\nHello there.\n");
        var recordings = Directory.CreateDirectory(Path.Combine(_suite, "TestResults", "recordings")).FullName;
        Directory.CreateDirectory(Path.Combine(recordings, "v.frames"));
        File.WriteAllText(Path.Combine(recordings, "v.mp4"), "not a video");
        File.WriteAllText(Path.Combine(recordings, "v.frames", "01-hello.png"), "not a picture");
        new Bruinet.Narrator.BddVideoTimeline("V", [new Bruinet.Narrator.BddSceneTimeline(1, "Hello", null, "a.mp4", 7, BddStepResultStatus.Passed, [], [new Bruinet.Narrator.BddTimedClip("Hello there.", null, 0.5, 2)], [])])
            .Save(Path.Combine(recordings, "v.timeline.json"));

        var html = BddPreview.Render(File.ReadAllText(path), path, new BddPreviewOptions { ImageUrl = file => "https://host/" + Path.GetFileName(file) }).Html;

        Assert.Contains("<video id=\"uat-timeline-video\" controls preload=\"metadata\" src=\"https://host/v.mp4\">", html, StringComparison.Ordinal);
        Assert.Contains("data-at=\"0.5\" data-end=\"2\" data-at-line=\"9\"", html, StringComparison.Ordinal);
        Assert.Contains("<figure class=\"uat-video-frame\" data-line=\"3\"><img src=\"https://host/01-hello.png\"", html, StringComparison.Ordinal);
        Assert.Contains("<figcaption>0:07 in the made video</figcaption>", html, StringComparison.Ordinal);
    }
}
