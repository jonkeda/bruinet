using Bruinet.Narrator;

namespace VisualStudio.Videos.Stage;

/// <summary>
/// Makes a script's video again from scenes that are already recorded, with no app and no desktop:
/// what the script says about the look (marks, focus, blur, fades, music, the avatar, outputs) is
/// composition, so changing it needs no new recording. Opt-in: <c>BRUINET_STITCH</c> names the scenes
/// folder, <c>BRUINET_STITCH_SCRIPT</c> the script (relative to the output folder), and the video goes
/// beside the folder as <c>&lt;folder&gt;.stitched.mp4</c>.
/// </summary>
public sealed class StitchAgain
{
    [Fact]
    public async Task TheVideo_IsMadeAgain_FromItsRecordedScenes()
    {
        var scenes = Environment.GetEnvironmentVariable("BRUINET_STITCH");
        if (string.IsNullOrWhiteSpace(scenes))
        {
            return;
        }

        var path = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, Environment.GetEnvironmentVariable("BRUINET_STITCH_SCRIPT") ?? @"VideoScripts\demo.video.md"));
        var parse = BddVideoScriptParser.Parse(await File.ReadAllTextAsync(path), path);
        var script = Assert.IsType<BddVideoScript>(parse.Script);
        Assert.DoesNotContain(parse.Diagnostics, diagnostic => diagnostic.Severity == BddDiagnosticSeverity.Error);

        // Scenes that failed are shown here, whatever the script says: this is for looking at the look.
        var marks = BddTouchMarks.For(script);
        marks = marks with { Look = marks.Look with { StopOnFailure = false } };
        var video = scenes.TrimEnd('\\', '/') + ".stitched.mp4";
        var made = await BddVideoComposer.StitchAsync(script.Title, scenes, video, script.Scenes.Count, CancellationToken.None, marks);

        VisualStudioStage.Note($"stitched {made.Video}; outputs [{string.Join(", ", made.Outputs.Select(Path.GetFileName))}]; warnings [{string.Join(" | ", made.Warnings)}]");
        Assert.True(new FileInfo(made.Video).Length > 0);
    }
}
