using System.Globalization;
using System.Text;
using System.Text.Json;

namespace Bruinet.Narrator;

/// <summary>A mouth shape at a time of a spoken line.</summary>
/// <param name="At">Seconds from the start of the line's sound.</param>
/// <param name="Shape">One of <see cref="BddMouth.Shapes"/>.</param>
public sealed record BddMouthCue(double At, char Shape);

/// <summary>
/// The mouth shapes an avatar draws, and the cues a voice gives for a line: which shape at which time.
/// A voice that reports its visemes while it speaks (an Azure Speech neural voice, a Windows voice) has
/// them kept beside the line's clip as <c>&lt;clip&gt;.mouth.json</c>; a line with none keeps the mouth
/// that follows the loudness.
/// </summary>
public static class BddMouth
{
    /// <summary>The mouth at rest: shut, as between lines.</summary>
    public const char Rest = 'R';

    /// <summary>
    /// The shapes, a letter each: <c>R</c> at rest, <c>M</c> lips pressed (m, b, p), <c>S</c> a little open with
    /// the teeth near (s, t, k, ee), <c>A</c> open (eh, uh), <c>W</c> wide open (ah), <c>O</c> round (oh),
    /// <c>U</c> a small round (oo, w), <c>F</c> the teeth on the lip (f, v), <c>L</c> the tongue up (l, th).
    /// </summary>
    public const string Shapes = "RMSAWOUFL";

    /// <summary>The extension of a clip's cues, beside its sound.</summary>
    public const string Extension = ".mouth.json";

    // The 22 visemes a Windows voice and Azure Speech both number 0 to 21, each as one of the shapes.
    private const string ByViseme = "RAWOAOSUOWOWASLSULFSSM";

    /// <summary>The shape of a viseme as a Windows voice and Azure Speech number them (0 to 21); at rest for any other number.</summary>
    /// <param name="viseme">The viseme's number.</param>
    public static char FromViseme(int viseme) => viseme >= 0 && viseme < ByViseme.Length ? ByViseme[viseme] : Rest;

    /// <summary>How far a shape opens the mouth, 0 to 1: what a page that draws no shapes shows for it.</summary>
    /// <param name="shape">One of <see cref="Shapes"/>.</param>
    public static double Opening(char shape) => shape switch
    {
        'W' => 1,
        'A' => 0.7,
        'O' => 0.65,
        'L' => 0.45,
        'S' => 0.3,
        'U' => 0.3,
        'F' => 0.2,
        _ => 0,
    };

    /// <summary>Where a clip's cues are kept: beside its sound, with <see cref="Extension"/>.</summary>
    /// <param name="clipPath">The clip's sound (<c>.wav</c>, <c>.opus</c>).</param>
    public static string PathOf(string clipPath)
    {
        ArgumentNullException.ThrowIfNull(clipPath);
        return Path.ChangeExtension(clipPath, null) + Extension;
    }

    /// <summary>The cues as they are kept: <c>{ "source": "...", "cues": [[0.05, "A"], ...] }</c>.</summary>
    /// <param name="source">Who gave them, e.g. <c>azure-speech-service</c>.</param>
    /// <param name="cues">The cues, in time order.</param>
    public static string Json(string source, IReadOnlyList<BddMouthCue> cues)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(cues);
        var json = new StringBuilder();
        json.Append("{\"source\":").Append(JsonSerializer.Serialize(source)).Append(",\"cues\":[")
            .AppendJoin(',', cues.Select(cue => string.Create(CultureInfo.InvariantCulture, $"[{cue.At:0.###},\"{cue.Shape}\"]")))
            .Append("]}");
        return json.ToString();
    }

    /// <summary>Reads kept cues; none for text that is not cues.</summary>
    /// <param name="json">The file's text.</param>
    public static IReadOnlyList<BddMouthCue> Parse(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            if (document.RootElement.ValueKind != JsonValueKind.Object || !document.RootElement.TryGetProperty("cues", out var cues) || cues.ValueKind != JsonValueKind.Array)
            {
                return [];
            }

            var read = new List<BddMouthCue>();
            foreach (var cue in cues.EnumerateArray())
            {
                if (cue.ValueKind == JsonValueKind.Array && cue.GetArrayLength() == 2 && cue[0].ValueKind == JsonValueKind.Number && cue[0].TryGetDouble(out var at) && cue[1].ValueKind == JsonValueKind.String && cue[1].GetString() is { Length: 1 } shape && Shapes.Contains(shape[0], StringComparison.Ordinal))
                {
                    read.Add(new BddMouthCue(at, shape[0]));
                }
            }

            return read;
        }
        catch (JsonException)
        {
            return [];
        }
    }

    /// <summary>The cues kept for a clip, or none when it has no file.</summary>
    /// <param name="clipPath">The clip's sound.</param>
    public static IReadOnlyList<BddMouthCue> Load(string clipPath)
        => File.Exists(PathOf(clipPath)) ? Parse(File.ReadAllText(PathOf(clipPath))) : [];

    /// <summary>
    /// A line's shapes, a letter for each frame: the shape whose cue is the last at or before the frame, except
    /// that pressed lips or teeth on the lip anywhere in the frame are shown, however short: a missed m or f
    /// is what a viewer sees.
    /// </summary>
    /// <param name="cues">The line's cues, in time order.</param>
    /// <param name="length">The line's length in seconds.</param>
    /// <param name="framesPerSecond">How many frames a second.</param>
    public static string Track(IReadOnlyList<BddMouthCue> cues, double length, int framesPerSecond)
    {
        ArgumentNullException.ThrowIfNull(cues);
        var frames = Math.Max(0, (int)Math.Round(length * framesPerSecond));
        var track = new StringBuilder(frames);
        for (var frame = 0; frame < frames; frame++)
        {
            var (from, to) = ((double)frame / framesPerSecond, (frame + 1d) / framesPerSecond);
            var shape = Rest;
            foreach (var cue in cues)
            {
                if (cue.At <= from)
                {
                    shape = cue.Shape;
                }
                else if (cue.At < to && cue.Shape is 'M' or 'F')
                {
                    shape = cue.Shape;
                    break;
                }
            }

            track.Append(shape);
        }

        return track.ToString();
    }
}
