using System.Security.Cryptography;
using System.Text;

namespace Bruinet.Narrator;

/// <summary>What a kept scene's recording is worth.</summary>
public enum BddSceneState
{
    /// <summary>No recording of the scene.</summary>
    NotRecorded,

    /// <summary>Recorded, but a step failed.</summary>
    Failed,

    /// <summary>Recorded from another text: the scene's lines, its scenario's steps, the voice or the beat changed since.</summary>
    OutOfDate,

    /// <summary>Recorded, passed, and current.</summary>
    Recorded,
}

/// <summary>
/// A script's scenes kept between recordings: each scene is recorded on its own into
/// <c>&lt;Recordings&gt;\&lt;script&gt;.scenes\scene-NN</c>, a scene recorded again replaces that scene
/// only, and the video is stitched from the latest recording of every scene.
/// </summary>
public static class BddKeptScenes
{
    /// <summary>The folder a script's scenes are kept in: its working set, with no time stamp.</summary>
    /// <param name="recordingsFolder">The Recordings folder.</param>
    /// <param name="scriptPath">The video script.</param>
    public static string Folder(string recordingsFolder, string scriptPath)
    {
        ArgumentNullException.ThrowIfNull(recordingsFolder);
        ArgumentNullException.ThrowIfNull(scriptPath);
        return Path.Combine(recordingsFolder, NameOf(scriptPath) + ".scenes");
    }

    /// <summary>A scene's folder in a scenes folder.</summary>
    /// <param name="scenesFolder">The scenes folder.</param>
    /// <param name="number">The scene's number, from 1.</param>
    public static string SceneFolder(string scenesFolder, int number) => Path.Combine(scenesFolder, $"scene-{number:00}");

    /// <summary>A script's name: its file name without <c>.video.md</c>.</summary>
    /// <param name="scriptPath">The video script.</param>
    public static string NameOf(string scriptPath)
    {
        var file = Path.GetFileName(scriptPath);
        return file.EndsWith(BddVideoScript.Extension, StringComparison.OrdinalIgnoreCase) ? file[..^BddVideoScript.Extension.Length] : Path.GetFileNameWithoutExtension(file);
    }

    /// <summary>
    /// What a scene's recording depends on, as one value: its name, its lines, its scenario's steps,
    /// the voice and the beat. A recording made from another value is out of date.
    /// </summary>
    /// <param name="plan">The scene.</param>
    /// <param name="voice">The voice it is spoken in; null for the default.</param>
    /// <param name="beat">The wait after a step.</param>
    /// <param name="instructions">How a cloud voice says the lines; null for none.</param>
    /// <param name="pacing">The action pause and when lines are said; null for the default.</param>
    public static string Hash(BddVideoScenePlan plan, string? voice, TimeSpan beat, string? instructions = null, BddScenePacing? pacing = null)
    {
        ArgumentNullException.ThrowIfNull(plan);
        var text = new StringBuilder();
        void Add(string? value) => text.Append(value ?? string.Empty).Append('\n');

        Add(plan.Scene.Name);
        Add(plan.Address);
        Add(plan.Scene.Intro);
        Add(plan.Scene.Outro);
        Add(voice);
        Add(((long)beat.TotalMilliseconds).ToString(System.Globalization.CultureInfo.InvariantCulture));

        // Always: a scene kept before its actions were paced was recorded too fast, so it is out of date.
        pacing ??= BddScenePacing.Default;
        Add(string.Create(System.Globalization.CultureInfo.InvariantCulture, $"pacing: {(long)pacing.Pause.TotalMilliseconds} {pacing.Say}"));

        // Only when text is typed, so a scene kept before typing existed is not out of date.
        if (pacing.Typing > TimeSpan.Zero)
        {
            Add(string.Create(System.Globalization.CultureInfo.InvariantCulture, $"typing: {(long)pacing.Typing.TotalMilliseconds}"));
        }

        // Only when there is one: a file beside the scene is read while it records. A drawing is not: its pane is
        // drawn when the video is stitched, from the recording's step times, so it asks for no new recording.
        if (plan.Scene.Beside is { } beside && !BddSlidePictures.IsDrawing(beside))
        {
            Add("beside: " + beside);
        }

        // Only when there are any, so a scene kept before instructions existed is not out of date.
        if (instructions is not null)
        {
            Add("instructions: " + instructions);
        }

        // Likewise the suite's pronunciations: a term changed makes the scenes out of date.
        if (plan.Pronunciations is { } pronunciations)
        {
            Add("pronunciations: " + pronunciations.Fingerprint);
        }

        foreach (var step in plan.Steps)
        {
            Add(BddVideoScriptCheck.Written(step));
            Add(plan.Says.TryGetValue(step.Source.LineNumber, out var line) ? line.Say : null);

            // A step's Speed is not here: it is read from the script when the video is stitched (BddSceneSpeed.WithSpeeds).
        }

        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text.ToString())))[..16];
    }

    /// <summary>A scene's kept recording; null when it has none, or none that can be read.</summary>
    /// <param name="scenesFolder">The scenes folder.</param>
    /// <param name="number">The scene's number, from 1.</param>
    public static BddSceneTimeline? Recorded(string scenesFolder, int number)
    {
        var path = Path.Combine(SceneFolder(scenesFolder, number), BddSceneTimeline.FileName);
        if (!File.Exists(path))
        {
            return null;
        }

        try
        {
            return BddSceneTimeline.Load(path);
        }
        catch (Exception exception) when (exception is System.Text.Json.JsonException or InvalidDataException or IOException)
        {
            return null;
        }
    }

    /// <summary>How the warning of a kept scene that says other words starts: a stitch writes it anew each time.</summary>
    internal const string OtherWordsWarning = "The kept recording says other words than the script:";

    /// <summary>
    /// The lines a kept scene says that the script no longer has for it: its speech was made when it was recorded, and a
    /// stitch takes it as it is. Empty when the kept scene says what the script says.
    /// </summary>
    /// <param name="kept">The kept scene.</param>
    /// <param name="plan">The scene as the script has it now.</param>
    internal static IReadOnlyList<string> OtherWords(BddSceneTimeline kept, BddVideoScenePlan plan)
        => OtherWords(kept, plan.Says.Select(say => ((string?)$"line-{say.Key}.wav", (string?)say.Value.Say)).Append(("intro.wav", plan.Scene.Intro)).Append(("outro.wav", plan.Scene.Outro)));

    /// <summary>
    /// The lines a kept scene says that are not among <paramref name="said"/>, what the script says in it now, each
    /// with the clip it is kept as: a line moved to another step is another line.
    /// </summary>
    internal static IReadOnlyList<string> OtherWords(BddSceneTimeline kept, IEnumerable<(string? Wav, string? Text)> said)
    {
        var now = said.Where(line => !string.IsNullOrWhiteSpace(line.Text)).Select(line => (line.Wav, Text: Plain(line.Text!))).ToList();
        return [.. kept.Clips
            .Where(clip => !string.IsNullOrWhiteSpace(clip.Text))
            .Where(clip => !now.Any(line => string.Equals(line.Text, Plain(clip.Text), StringComparison.Ordinal) && (clip.Wav is null || line.Wav is null || string.Equals(line.Wav, clip.Wav, StringComparison.OrdinalIgnoreCase))))
            .Select(clip => clip.Text)];
    }

    /// <summary>A kept scene's warnings with the one about other words as it is now.</summary>
    internal static IReadOnlyList<string> WithOtherWords(BddSceneTimeline kept, BddVideoScenePlan plan)
    {
        var others = OtherWords(kept, plan);
        var rest = kept.Warnings.Where(warning => !warning.StartsWith(OtherWordsWarning, StringComparison.Ordinal));
        return others.Count == 0
            ? [.. rest]
            : [.. rest, $"{OtherWordsWarning} '{kept.Name}' says, or says at another step, \"{string.Join("\", \"", others)}\". Say it again (video revoice) or record it again."];
    }

    // A line without its markup and with single spaces: what is compared, not what is said.
    private static string Plain(string text)
        => string.Join(' ', System.Text.RegularExpressions.Regex.Replace(text, "<[^>]*>", " ", System.Text.RegularExpressions.RegexOptions.None, TimeSpan.FromSeconds(1)).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    /// <summary>What a scene's kept recording is worth against the scene as it is now.</summary>
    /// <param name="scenesFolder">The scenes folder.</param>
    /// <param name="number">The scene's number, from 1.</param>
    /// <param name="hash">The scene's <see cref="Hash"/> now.</param>
    public static BddSceneState State(string scenesFolder, int number, string hash)
    {
        if (Recorded(scenesFolder, number) is not { Video: { } video } timeline ||
            !File.Exists(Path.Combine(SceneFolder(scenesFolder, number), video)))
        {
            return BddSceneState.NotRecorded;
        }

        if (!string.Equals(timeline.Hash, hash, StringComparison.Ordinal))
        {
            return BddSceneState.OutOfDate;
        }

        return timeline.Status == BddStepResultStatus.Passed ? BddSceneState.Recorded : BddSceneState.Failed;
    }
}
