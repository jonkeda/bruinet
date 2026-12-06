using System.Net;
using System.Text;
using Bruinet.Narrator;
using System.Globalization;

namespace Bruinet.Bdd.Preview;

// A video script as it will play: each scene's scenario with every step, what is said before it,
// and which steps run silently; the check's diagnostics at their lines.
internal sealed class BddVideoScriptPreviewWriter(string text, string filePath, BddPreviewOptions options)
{
    private readonly StringBuilder _html = new();
    private readonly HashSet<BddDiagnostic> _shown = [];
    private BddVideoScriptCheck _check = null!;
    private IReadOnlyList<BddPartLength> _lengths = [];
    private BddTimelineView? _timeline;

    public BddPreviewResult Write()
    {
        _check = BddVideoScriptCheck.Check(text, filePath);
        _html.Append(CultureInfo.InvariantCulture, $"<article class=\"uat-doc\" data-kind=\"video\" data-file=\"{Encode(Path.GetFileName(filePath))}\">\n");
        if (_check.Script is not { } script)
        {
            Diagnostics(_ => true, all: true);
            _html.Append("</article>\n");
            return new BddPreviewResult(_html.ToString(), _check.Diagnostics);
        }

        _html.Append(CultureInfo.InvariantCulture, $"<h1 class=\"uat-title\" data-line=\"1\"><span class=\"uat-kw\">Video</span> {Encode(script.Title)}{BddPreviewRecord.Button(options.Record, "data-record-file", "Record", "Record the video: run its scenes, with the voice")}</h1>\n");
        var fields = new List<(string Field, string Value)>();
        if (script.Voice is { } voice)
        {
            fields.Add(("Voice", voice));
        }

        if (script.Beat is { } beat)
        {
            fields.Add(("Beat", $"{beat.TotalMilliseconds:0} ms"));
        }

        // How long the video will be, said before anything is recorded: a scene's steps take their own time on top.
        _lengths = BddVideoLength.Of(script);
        if (_lengths.Count > 0)
        {
            fields.Add(("Length", BddVideoLength.Show(BddVideoLength.Total(_lengths)) + (_lengths.Any(part => part.AtLeast) ? " at least" : string.Empty)));
        }

        if (fields.Count > 0)
        {
            _html.Append("<p class=\"uat-video-fields\" data-line=\"1\">");
            _html.AppendJoin(" · ", fields.Select(field => $"<span class=\"uat-kw\">{field.Field}</span> {Encode(field.Value)}"));
            _html.Append("</p>\n");
        }

        _html.Append(BddPreviewRecord.List(options.Recordings));
        _timeline = Timeline();
        if (_timeline.Parts.Count > 0)
        {
            _html.Append(BddVideoTimelineView.Html(_timeline, "uat-timeline", new BddTimelineHtmlOptions
            {
                VideoUrl = _timeline.Video is { } video ? options.ImageUrl(video) : null,
                FileUrl = options.ImageUrl,
            }));
        }

        var firstScene = script.Scenes.Count == 0 ? int.MaxValue : script.Scenes[0].Line;
        Diagnostics(line => line < firstScene);
        for (var index = 0; index < script.Scenes.Count; index++)
        {
            var scene = script.Scenes[index];
            var next = index + 1 < script.Scenes.Count ? script.Scenes[index + 1].Line : int.MaxValue;
            WriteScene(scene, index + 1, _check.Scenes.FirstOrDefault(plan => plan.Scene == scene));
            Diagnostics(line => line >= scene.Line && line < next);
        }

        Diagnostics(_ => true, all: true);
        _html.Append("</article>\n");
        return new BddPreviewResult(_html.ToString(), _check.Diagnostics);
    }

    private void WriteScene(BddVideoScene scene, int number, BddVideoScenePlan? plan)
    {
        var kind = scene.Slide is { } slide ? $"Slide {number}</span> <span class=\"uat-kw\">{slide.Layout}" : $"Scene {number}";
        _html.Append(CultureInfo.InvariantCulture, $"<h2 class=\"uat-scenario\" data-line=\"{scene.Line}\"><span class=\"uat-kw\">{kind}</span> {Encode(scene.Name)}{Length(number)}</h2>\n");
        Picture(scene);
        if (scene.Slide is { } shown && (shown.Source ?? shown.Output) is { } file)
        {
            // What the slide reads when the video is made: the file, and the part of it.
            var part = shown.Section is { } section ? $" · <span class=\"uat-kw\">Section</span> {Encode(section)}" : string.Empty;
            _html.Append(CultureInfo.InvariantCulture, $"<p class=\"uat-video-fields\" data-line=\"{scene.Line}\"><span class=\"uat-kw\">{(shown.Output is null ? "Source" : "Output")}</span> {Encode(file)}{part}</p>\n");
        }

        if (scene.Scenario is { } address)
        {
            var name = plan is null ? address : $"{plan.Scenario.Name} ({Path.GetFileName(plan.FeatureFile)})";
            _html.Append(CultureInfo.InvariantCulture, $"<p class=\"uat-video-scenario\" data-line=\"{scene.ScenarioLine}\" title=\"{Encode(address)}\"><span class=\"uat-kw\">Scenario</span> {Encode(name)}</p>\n");
        }

        if (scene.Intro is { } intro)
        {
            _html.Append(CultureInfo.InvariantCulture, $"<p class=\"uat-video-say\" data-line=\"{scene.ScenarioLine}\">{Said(intro)}</p>\n");
        }

        if (plan is not null)
        {
            _html.Append(CultureInfo.InvariantCulture, $"<ol class=\"uat-steps\" data-line=\"{scene.ScenarioLine}\">\n");
            foreach (var step in plan.Steps)
            {
                var say = plan.Says.GetValueOrDefault(step.Source.LineNumber);
                var line = say?.Line ?? scene.ScenarioLine;
                var spoken = say is null
                    ? "<span class=\"uat-video-silent\">silent</span>"
                    : $"<span class=\"uat-video-say\">{Said(say.Say)}</span>";
                _html.Append(CultureInfo.InvariantCulture, $"<li class=\"uat-step\" data-line=\"{line}\"><span class=\"uat-kw\">{step.Keyword}</span><span class=\"uat-text\">{Encode(step.Text)}{spoken}</span></li>\n");
            }

            _html.Append("</ol>\n");
        }

        if (scene.Outro is { } outro)
        {
            _html.Append(CultureInfo.InvariantCulture, $"<p class=\"uat-video-say\" data-line=\"{scene.Line}\">{Said(outro)}</p>\n");
        }
    }

    // The made video's timeline (E2): the script's own video in the Recordings folder, else the check's estimate.
    private BddTimelineView Timeline()
    {
        var name = BddKeptScenes.NameOf(filePath) + ".mp4";
        var video = options.Recordings.FirstOrDefault(recording => string.Equals(recording.Name, name, StringComparison.OrdinalIgnoreCase))?.Path
            ?? BddVideoTimelineView.VideoOf(filePath, Path.Combine(_check.ConfigDirectory ?? Path.GetDirectoryName(filePath)!, "TestResults", "recordings"));
        var timelinePath = video is null ? null : Path.ChangeExtension(video, ".timeline.json");
        var timeline = timelinePath is not null && File.Exists(timelinePath) ? BddVideoTimeline.Load(timelinePath) : null;
        return BddVideoTimelineView.Of(_check, timeline, timeline is null ? null : video, text, timeline is null ? null : File.GetLastWriteTimeUtc(timelinePath!));
    }

    // A part's picture from the made video (<name>.frames, written by --png) beside its text, with its length, and
    // marked when the script changed the part since (E1).
    private void Picture(BddVideoScene scene)
    {
        if (_timeline?.Parts.FirstOrDefault(part => part.Line == scene.Line) is not { Picture: { } picture } part || options.ImageUrl(picture) is not { } url)
        {
            return;
        }

        var length = BddVideoLength.Show(TimeSpan.FromSeconds(part.End - part.Start));
        _html.Append(CultureInfo.InvariantCulture, $"<figure class=\"uat-video-frame{(part.Stale ? " uat-video-stale" : string.Empty)}\" data-line=\"{scene.Line}\"><img src=\"{Encode(url)}\" alt=\"{Encode(scene.Name)}, as the made video shows it\" loading=\"lazy\"><figcaption>{length} in the made video{(part.Stale ? ", changed since: the picture is of the old part" : string.Empty)}</figcaption></figure>\n");
    }

    // A part's length beside its name; a scene's is the least it takes.
    private string Length(int number)
        => _lengths.Count >= number
            ? $" <span class=\"uat-video-silent\">{BddVideoLength.Show(_lengths[number - 1].Length)}{(_lengths[number - 1].AtLeast ? "+" : string.Empty)}</span>"
            : string.Empty;

    private void Diagnostics(Func<int, bool> atLine, bool all = false)
    {
        foreach (var diagnostic in _check.Diagnostics.Where(d => !_shown.Contains(d) && (all || (IsOwn(d) && atLine(d.Location.LineNumber)))).ToList())
        {
            _shown.Add(diagnostic);
            var severity = diagnostic.Severity == BddDiagnosticSeverity.Error ? "error" : "warning";
            _html.Append(CultureInfo.InvariantCulture, $"<div class=\"uat-diag\" data-severity=\"{severity}\" data-code=\"{Encode(diagnostic.Code)}\" data-line=\"{diagnostic.Location.LineNumber}\">");
            _html.Append(CultureInfo.InvariantCulture, $"<span class=\"uat-diag-code\">{Encode(diagnostic.Code)}</span> {Encode(diagnostic.Message)}</div>\n");
        }
    }

    // What is said, as the captions show it (no tags), with a mark when the line has SSML.
    private static string Said(string text)
    {
        var line = Bruinet.Narrator.SpokenLine.Parse(text);
        return line.HasMarkup
            ? $"{Encode(line.Plain)} <span class=\"uat-video-markup\" title=\"SSML: {Encode(string.Join(", ", line.ElementsUsed))}\">SSML</span>"
            : Encode(line.Plain);
    }

    // A diagnostic of another file (pronunciations.md) has a line of its own: it is shown at the end, not at the script's line of that number.
    private bool IsOwn(BddDiagnostic diagnostic)
        => diagnostic.Location.FilePath is null || _check.Script is null || string.Equals(diagnostic.Location.FilePath, _check.Script.FilePath, StringComparison.OrdinalIgnoreCase);

    private static string Encode(string value) => WebUtility.HtmlEncode(value);
}
