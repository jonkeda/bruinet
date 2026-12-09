using System.Globalization;
using System.Text;

namespace Bruinet.Narrator;

/// <summary>A stretch of a scene that the made video plays faster, or leaves out.</summary>
/// <param name="Start">Where it starts, in seconds.</param>
/// <param name="End">Where it ends, in seconds; equal to <paramref name="Start"/> once a cut is made.</param>
/// <param name="Speed">How many times faster it plays; <see cref="BddSceneSpeed.Cut"/> for left out.</param>
public sealed record BddSpedSpan(double Start, double End, double Speed);

/// <summary>
/// A script's <c>Speed</c> for a step: the wait of that step (a build, an install, a sign-in) played
/// faster or cut out of the made video. Only what comes after the step's spoken line is touched, so a
/// line is always heard at its own speed over the picture it was said to. The scene is recorded as it
/// ran; the video's time is shortened when it is made, and every time in its timeline with it.
/// </summary>
public static class BddSceneSpeed
{
    /// <summary>The <c>Speed</c> of a step whose wait is left out.</summary>
    public const double Cut = 0;

    /// <summary>The <c>Speed</c> of a step left out whole (<c>hide</c>): from the end of the step before it to its own end.</summary>
    public const double Hide = -1;

    /// <summary>
    /// The slowest a step may play: a quarter of real time. Under 1, the step is slowed down whole, its start
    /// included, for a step that is over before the eye finds it; the line is still said at its own speed.
    /// </summary>
    public const double Slowest = 0.25;

    /// <summary>The most a step may be sped up.</summary>
    public const double Fastest = 64;

    // What stays at its own speed: the start of the wait, so the viewer sees what is waited for begin.
    private const double LeadIn = 0.4;

    // A wait shorter than this is left as it is.
    private const double Shortest = 1.0;

    /// <summary>Reads a <c>Speed</c> cell: <c>8x</c>, <c>8</c>, <c>2.5x</c>, <c>0.5x</c>, <c>cut</c> or <c>hide</c>.</summary>
    /// <param name="cell">The cell.</param>
    /// <param name="speed">The speed; <see cref="Cut"/> for <c>cut</c>, <see cref="Hide"/> for <c>hide</c>; null for an empty cell.</param>
    /// <returns>Whether the cell is empty or a speed.</returns>
    public static bool TryParse(string? cell, out double? speed)
    {
        speed = null;
        var text = cell?.Trim() ?? string.Empty;
        if (text.Length == 0)
        {
            return true;
        }

        if (text.Equals("cut", StringComparison.OrdinalIgnoreCase))
        {
            speed = Cut;
            return true;
        }

        if (text.Equals("hide", StringComparison.OrdinalIgnoreCase))
        {
            speed = Hide;
            return true;
        }

        var number = text.TrimEnd('x', 'X', '×').TrimEnd();
        if (double.TryParse(number, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var times) && times is >= Slowest and <= Fastest && times != 1)
        {
            speed = times;
            return true;
        }

        return false;
    }

    /// <summary>
    /// The stretches of a recorded scene to speed up or cut: for each step with a speed, from a moment
    /// after its line has been said (or after it started, when it has none) to its end.
    /// </summary>
    /// <param name="scene">The scene as recorded.</param>
    public static IReadOnlyList<BddSpedSpan> Spans(BddSceneTimeline scene)
    {
        ArgumentNullException.ThrowIfNull(scene);
        var spans = new List<BddSpedSpan>();
        var after = 0d;
        var ordered = scene.Steps.OrderBy(step => step.Start).ToList();
        for (var index = 0; index < ordered.Count; index++)
        {
            var step = ordered[index];
            if (step.Speed is not { } speed)
            {
                continue;
            }

            var end = Math.Min(step.End, scene.Duration);
            if (speed <= Hide)
            {
                // The whole step, its start included: from where the step before it ended.
                var from = Math.Max(after, index > 0 ? Math.Min(ordered[index - 1].End, step.Start) : step.Start);
                if (end > from)
                {
                    spans.Add(new BddSpedSpan(from, end, Cut));
                    after = end;
                }

                continue;
            }

            if (speed is > Cut and < 1)
            {
                // Slowed down: the whole step, so the action is seen; there is no wait to keep.
                var slowFrom = Math.Max(after, step.Start);
                if (end > slowFrom)
                {
                    spans.Add(new BddSpedSpan(slowFrom, end, speed));
                    after = end;
                }

                continue;
            }

            var said = scene.Clips.Where(clip => clip.Start < step.End && clip.End > step.Start).Select(clip => clip.End).DefaultIfEmpty(step.Start).Max();
            var start = Math.Max(after, Math.Max(step.Start, said) + LeadIn);
            if (end - start < Shortest)
            {
                continue;
            }

            spans.Add(new BddSpedSpan(start, end, speed));
            after = end;
        }

        return spans;
    }

    /// <summary>
    /// A kept scene with the speeds the script says now, read when the video is stitched: a step's <c>Speed</c> is set,
    /// changed or taken away without recording the scene again.
    /// </summary>
    /// <param name="scene">The kept scene.</param>
    /// <param name="speeds">The script's speeds, by the step's line in its feature file.</param>
    public static BddSceneTimeline WithSpeeds(BddSceneTimeline scene, IReadOnlyDictionary<int, double> speeds)
    {
        ArgumentNullException.ThrowIfNull(scene);
        ArgumentNullException.ThrowIfNull(speeds);
        return scene with { Steps = [.. scene.Steps.Select(step => step with { Speed = speeds.TryGetValue(step.Line, out var speed) ? speed : null })] };
    }

    /// <summary>Where a moment of the recorded scene is in the made video.</summary>
    /// <param name="spans">The scene's stretches, in order.</param>
    /// <param name="time">The moment, in the scene's seconds.</param>
    public static double Map(IReadOnlyList<BddSpedSpan> spans, double time)
    {
        ArgumentNullException.ThrowIfNull(spans);
        var saved = 0d;
        foreach (var span in spans)
        {
            if (time <= span.Start)
            {
                break;
            }

            var inside = Math.Min(time, span.End) - span.Start;
            saved += inside - Played(inside, span.Speed);
        }

        return time - saved;
    }

    /// <summary>
    /// The scene as the made video shows it: its length, steps, lines and marks moved to where they are
    /// once the stretches are shortened, and the stretches themselves as <see cref="BddSceneTimeline.Sped"/>.
    /// </summary>
    /// <param name="scene">The scene as recorded.</param>
    /// <param name="spans">Its stretches, from <see cref="Spans"/>.</param>
    public static BddSceneTimeline Apply(BddSceneTimeline scene, IReadOnlyList<BddSpedSpan> spans)
    {
        ArgumentNullException.ThrowIfNull(scene);
        ArgumentNullException.ThrowIfNull(spans);
        if (spans.Count == 0)
        {
            return scene;
        }

        double At(double time) => Map(spans, time);
        return scene with
        {
            Duration = At(scene.Duration),
            Steps = [.. scene.Steps.Select(step => step with { Start = At(step.Start), End = At(step.End) })],
            // A line keeps its length: it is laid in at its new start and plays at its own speed.
            Clips = [.. scene.Clips.Select(clip => clip with { Start = At(clip.Start), End = At(clip.Start) + (clip.End - clip.Start) })],
            // A mark inside what is left out would flash at the jump: it goes, and the pointer moves on to the next.
            Interactions = scene.Interactions is { } marks ? Marks(marks) : null,
            BesideInteractions = scene.BesideInteractions?.Select(Marks).ToList(),
            Sped = [.. spans.Select(span => new BddSpedSpan(At(span.Start), At(span.End), span.Speed))],
        };

        IReadOnlyList<BddTimedInteraction> Marks(IReadOnlyList<BddTimedInteraction> marks)
            => [.. marks.Where(interaction => !spans.Any(span => span.Speed <= Cut && interaction.At > span.Start && interaction.At < span.End)).Select(interaction => interaction with { At = At(interaction.At) })];
    }

    /// <summary>
    /// ffmpeg's filters that shorten one scene's video: it is taken apart at the stretches, each sped
    /// part's frames brought closer and each cut part dropped, and joined again. Null when there is nothing to do.
    /// </summary>
    /// <param name="input">The scene's input number.</param>
    /// <param name="spans">Its stretches, in the recorded scene's seconds.</param>
    /// <param name="output">The label the shortened video gets.</param>
    public static string? Filter(int input, IReadOnlyList<BddSpedSpan> spans, string output)
    {
        ArgumentNullException.ThrowIfNull(spans);
        if (spans.Count == 0)
        {
            return null;
        }

        var parts = new List<(double Start, double? End, double Speed)>();
        var cursor = 0d;
        foreach (var span in spans)
        {
            if (span.Start > cursor)
            {
                parts.Add((cursor, span.Start, 1));
            }

            if (span.Speed > Cut)
            {
                parts.Add((span.Start, span.End, span.Speed));
            }

            cursor = span.End;
        }

        parts.Add((cursor, null, 1));

        var graph = new StringBuilder();
        graph.Append(CultureInfo.InvariantCulture, $"[{input}:v]split={parts.Count}");
        for (var index = 0; index < parts.Count; index++)
        {
            graph.Append(CultureInfo.InvariantCulture, $"[s{input}_{index}]");
        }

        graph.Append(';');
        for (var index = 0; index < parts.Count; index++)
        {
            var (start, end, speed) = parts[index];
            var trim = end is { } until ? $"trim=start={F(start)}:end={F(until)}" : $"trim=start={F(start)}";
            var time = speed != 1 ? $"setpts=(PTS-STARTPTS)/{F(speed)}" : "setpts=PTS-STARTPTS";
            graph.Append(CultureInfo.InvariantCulture, $"[s{input}_{index}]{trim},{time}[p{input}_{index}];");
        }

        for (var index = 0; index < parts.Count; index++)
        {
            graph.Append(CultureInfo.InvariantCulture, $"[p{input}_{index}]");
        }

        graph.Append(CultureInfo.InvariantCulture, $"concat=n={parts.Count}:v=1:a=0[{output}];");
        return graph.ToString();
    }

    // How long a stretch of the recording plays in the made video.
    private static double Played(double length, double speed) => speed > Cut ? length / speed : 0;

    private static string F(double value) => Math.Round(value, 3).ToString("0.###", CultureInfo.InvariantCulture);
}
