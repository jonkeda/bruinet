using System.CommandLine;
using Bruinet.Narrator;
using Bruinet.Recording;

namespace Bruinet.Cli.Video;

/// <summary><c>bruinet video</c>: checks video scripts and reels, and makes a reel from kept scenes (AD-047).</summary>
internal static class VideoCommands
{
    public static Command Build(CliIo io) => new("video", "Video scripts and reels: check them, and join several suites' kept scenes into one video.")
    {
        Check(io),
        Reel(io),
    };

    private static Command Check(CliIo io)
    {
        var file = new Argument<string>("file") { Description = "A video script (*.video.md) or a reel (*.reel.md)." };
        var command = new Command("check", "Check a video script or a reel: its form, its slides, and for a reel that every part's scenes are kept in its voice. Exit 1 on an error.") { file };
        command.Action(io, parsed =>
        {
            var path = Path.GetFullPath(parsed.GetValue(file)!, io.CurrentDirectory);
            var diagnostics = IsReel(path)
                ? BddReelComposer.Plan(File.ReadAllText(path), path).Diagnostics
                : BddVideoScriptCheck.Check(File.ReadAllText(path), path).Diagnostics;
            return Report(io, diagnostics);
        });
        return command;
    }

    private static Command Reel(CliIo io)
    {
        var file = new Argument<string>("file") { Description = "The reel (*.reel.md)." };
        var output = new Option<string?>("--out", "-o") { Description = "The video to write. Default: <name>.mp4 in the Recordings folder of the reel's repository (TestResults/recordings)." };
        var command = new Command("reel", "Make a reel: its slides, and the kept scenes of each video script it names, in one video and one voice.") { file, output };
        command.Action(io, (parsed, cancellationToken) => ReelAsync(
            io, Path.GetFullPath(parsed.GetValue(file)!, io.CurrentDirectory), parsed.GetValue(output) is { } given ? Path.GetFullPath(given, io.CurrentDirectory) : null, Environment.GetEnvironmentVariable, cancellationToken));
        return command;
    }

    /// <summary>Plans the reel, says what stops it, and makes it. Exit 0 made, 1 the reel has errors.</summary>
    internal static async Task<int> ReelAsync(CliIo io, string path, string? video, Func<string, string?> read, CancellationToken cancellationToken)
    {
        var plan = BddReelComposer.Plan(await File.ReadAllTextAsync(path, cancellationToken).ConfigureAwait(false), path, read);
        if (Report(io, plan.Diagnostics) != 0)
        {
            return 1;
        }

        var reel = plan.Reel!;
        var folder = Path.GetDirectoryName(path)!;
        var config = BddVideoScriptCheck.FindConfigDirectory(folder) ?? folder;
        var library = ClipLibrary.Find(config, read);
        var synthesizer = Speech.Find(reel.Voice, reel.Instructions, config, read, library: library);
        var renderer = plan.Items.Any(item => item.Slide is not null) ? SlideRenderers.Discover() ?? throw new InvalidOperationException(SlideRenderers.HowToGet) : null;
        var composed = await BddReelComposer.ComposeAsync(plan, video ?? BddReelComposer.DefaultVideo(path), renderer, synthesizer, cancellationToken).ConfigureAwait(false);
        foreach (var warning in composed.Warnings)
        {
            await io.Error.WriteLineAsync($"warning: {warning}").ConfigureAwait(false);
        }

        await io.Out.WriteLineAsync(composed.Video).ConfigureAwait(false);
        return 0;
    }

    private static bool IsReel(string path) => path.EndsWith(BddReel.Extension, StringComparison.OrdinalIgnoreCase);

    // Errors and warnings on stderr, as path:line: code message; 1 when any is an error.
    private static int Report(CliIo io, IReadOnlyList<BddDiagnostic> diagnostics)
    {
        foreach (var diagnostic in diagnostics)
        {
            var severity = diagnostic.Severity == BddDiagnosticSeverity.Error ? "error" : "warning";
            io.Error.WriteLine($"{severity}: {diagnostic.Location.FilePath}:{diagnostic.Location.LineNumber}: {diagnostic.Code} {diagnostic.Message}");
        }

        return diagnostics.Any(diagnostic => diagnostic.Severity == BddDiagnosticSeverity.Error) ? 1 : 0;
    }
}
