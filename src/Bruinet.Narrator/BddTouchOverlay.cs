using System.Globalization;
using System.Text;
using Bruinet.Core.Recording;

namespace Bruinet.Narrator;

/// <summary>Which touch marks a composed video gets.</summary>
public enum BddTouchMode
{
    /// <summary>Every mark: rings and ripples for taps, a travelling dot for swipes, outlines and chips.</summary>
    On,

    /// <summary>No marks: the video as recorded.</summary>
    Off,

    /// <summary>Only the target's outline and the key chips: no rings, ripples or swipe dots.</summary>
    OutlineOnly,

    /// <summary>
    /// A mouse pointer, for a desktop app: it glides to each target, arrives as the action runs and
    /// rests there; a click is a small ring at its tip. No outlines, and nothing over the target's text.
    /// </summary>
    Pointer,
}

/// <summary>
/// How a composed video shows the test's taps and swipes: the script's <c>Touches</c> and
/// <c>TouchColor</c>, over <see cref="ColorVariable"/>. Composition only: a scene's hash and its
/// raw video do not change with them.
/// </summary>
/// <param name="Mode">Which marks are drawn.</param>
/// <param name="Color">The accent, <c>#RRGGBB</c>.</param>
public sealed record BddTouchMarks(BddTouchMode Mode, string Color)
{
    /// <summary>
    /// The rest of what the script says about putting the video together (<see cref="BddVideoLook"/>): it
    /// travels with the marks, to every place that makes a video from a script.
    /// </summary>
    public BddVideoLook Look { get; init; } = BddVideoLook.None;

    /// <summary>The accent when nothing names one: Exact red.</summary>
    public const string DefaultColor = "#E8111E";

    /// <summary>The accent, when the script does not name one.</summary>
    public const string ColorVariable = "BRUINET_TOUCH_COLOR";

    /// <summary>Every mark, in Exact red.</summary>
    public static BddTouchMarks Default { get; } = new(BddTouchMode.On, DefaultColor);

    /// <summary>
    /// The marks a script asks for. Its accent, else the host's setting, else
    /// <see cref="ColorVariable"/>, else Exact red; a value that is not <c>#RRGGBB</c> is passed over.
    /// </summary>
    /// <param name="script">The video script; null for a run without one.</param>
    /// <param name="read">Reads a process variable; the process's by default.</param>
    /// <param name="setting">The host's touch colour setting (the Presenter's); null for none.</param>
    public static BddTouchMarks For(BddVideoScript? script, Func<string, string?>? read = null, string? setting = null)
    {
        read ??= Environment.GetEnvironmentVariable;
        var color = new[] { script?.TouchColor, setting, read(ColorVariable) }.FirstOrDefault(IsColor)?.Trim().ToUpperInvariant() ?? DefaultColor;
        return new BddTouchMarks(script?.Touches ?? BddTouchMode.On, color) { Look = script?.Look ?? BddVideoLook.None };
    }

    /// <summary>Whether a value is a colour a script may give: <c>#RRGGBB</c>.</summary>
    /// <param name="value">The value.</param>
    public static bool IsColor(string? value)
        => value?.Trim() is { Length: 7 } text && text[0] == '#' && text[1..].All(char.IsAsciiHexDigit);

    /// <summary>A script's <c>Touches</c> value, or null when it is not one.</summary>
    /// <param name="value">The value: on, off, outline-only or pointer.</param>
    public static BddTouchMode? ParseMode(string? value) => value?.Trim().ToLowerInvariant() switch
    {
        "on" => BddTouchMode.On,
        "off" => BddTouchMode.Off,
        "outline-only" => BddTouchMode.OutlineOnly,
        "pointer" => BddTouchMode.Pointer,
        _ => null,
    };
}

/// <summary>
/// Draws a video's touch marks from its timeline: an ASS subtitle track of vector shapes that
/// ffmpeg's <c>subtitles</c> filter (libass) burns into the composed video. A tap's ring closes in
/// before the tap, while the screen still shows what is pressed; then a dot and a ripple. A swipe is
/// a dot travelling with a trail and an arrow; typing is the field's outline and a keyboard chip; a
/// key is a chip in the corner. Every mark is the accent with a white stroke and a dark halo, so it
/// reads on light and dark screens, sized from the video's short side. With
/// <see cref="BddTouchMode.Pointer"/> the same log draws a mouse pointer instead: it travels to each
/// target in the half second before the action and stays there until the next.
/// </summary>
public static class BddTouchOverlay
{
    /// <summary>How long a tap's ring takes to close, before the tap.</summary>
    public const double PreRoll = 0.25;

    private const double Ripple = 0.4;
    private const double SwipeTravel = 0.4;
    private const double DoubleTapGap = 0.12;
    private const double ChipTime = 0.6;
    private const double ShortcutTime = 1.6;
    private const double TypeTime = 0.4;
    internal const double PointerTravel = 0.55;
    private const double PointerDwell = 0.2;

    /// <summary>The ASS file for a composed video; null when there is nothing to draw.</summary>
    /// <param name="timeline">The video's timeline, every scene on one clock.</param>
    /// <param name="width">The composed video's width.</param>
    /// <param name="height">The composed video's height.</param>
    /// <param name="marks">Which marks, in which colour.</param>
    public static string? Ass(BddVideoTimeline timeline, int width, int height, BddTouchMarks marks)
    {
        ArgumentNullException.ThrowIfNull(timeline);
        ArgumentNullException.ThrowIfNull(marks);
        var overlays = marks.Look.Labels.Count > 0 || marks.Look.Counter || marks.Look.Notes.Count > 0;
        if ((marks.Mode == BddTouchMode.Off && !overlays) || width <= 0 || height <= 0)
        {
            return null;
        }

        var draw = new Drawing(width, height, AssColor(marks.Color), marks.Mode == BddTouchMode.OutlineOnly);
        var sceneStart = 0d;
        foreach (var scene in timeline.Scenes)
        {
            var sceneEnd = sceneStart + scene.Duration;
            Overlays(draw, scene, marks.Look, sceneStart, sceneEnd);
            Notes(draw, scene, marks.Look, Frame.Of(scene, width, height), sceneEnd);

            // A compared scene has a list for each recording beside the first: each is marked on its own, with its own pointer.
            if (marks.Mode != BddTouchMode.Off && Frame.Of(scene, width, height) is { } frame)
            {
                Marks(draw, scene.Interactions, frame, marks, focus: marks.Look.Focus, sceneStart, sceneEnd);
                foreach (var other in scene.BesideInteractions ?? [])
                {
                    Marks(draw, other, frame, marks, focus: false, sceneStart, sceneEnd);
                }
            }

            // A stretch that plays faster says so while it does: the picture is not what the clock was.
            foreach (var span in marks.Mode == BddTouchMode.Off ? [] : scene.Sped ?? [])
            {
                draw.Faster(span);
            }

            sceneStart = sceneEnd;
        }

        return draw.Lines == 0 ? null : draw.ToString();
    }

    // One recording's marks in a scene: its taps, swipes and typing, or its pointer.
    private static void Marks(Drawing draw, IReadOnlyList<BddTimedInteraction>? interactions, Frame frame, BddTouchMarks marks, bool focus, double sceneStart, double sceneEnd)
    {
        if (interactions is not { Count: > 0 })
        {
            return;
        }

        var shown = new List<BddTimedInteraction>();
        for (var index = 0; index < interactions.Count; index++)
        {
            // Setting a field's text clears it first: one mark, the typing.
            if (interactions[index] is { Kind: InteractionKind.Clear } clear
                && index + 1 < interactions.Count
                && interactions[index + 1] is { Kind: InteractionKind.Type } typed
                && typed.Bounds == clear.Bounds
                && typed.At - clear.At < TypeTime)
            {
                continue;
            }

            shown.Add(interactions[index]);
        }

        if (focus)
        {
            foreach (var interaction in shown)
            {
                draw.Dim(interaction, frame, sceneStart, sceneEnd);
            }
        }

        if (marks.Mode == BddTouchMode.Pointer)
        {
            draw.Pointer(shown, frame, sceneStart, sceneEnd);
            return;
        }

        foreach (var interaction in shown)
        {
            draw.Mark(interaction, frame, sceneStart, sceneEnd);
        }
    }

    // Over a recorded scene, not a slide (a slide has its own title and subtitle): its lower third and step counter.
    private static void Overlays(Drawing draw, BddSceneTimeline scene, BddVideoLook look, double sceneStart, double sceneEnd)
    {
        if (scene.Scenario is null)
        {
            return;
        }

        if (look.Labels.LastOrDefault(label => label.Number == scene.Number) is { } label)
        {
            draw.Lower(sceneStart, sceneEnd, label.Text);
        }

        if (look.Counter)
        {
            for (var index = 0; index < scene.Steps.Count; index++)
            {
                draw.Counter(scene.Steps[index].Start, scene.Steps[index].End, index + 1, scene.Steps.Count);
            }
        }
    }

    // A callout next to the control its step acts on, from that action to a second after the step: it is drawn with the
    // marks, so a zoom brings it closer with the control.
    // How long a callout stands before its control's action, and after it.
    private const double NoteBefore = 1.5;
    private const double NoteAfter = 1.0;

    private static void Notes(Drawing draw, BddSceneTimeline scene, BddVideoLook look, Frame? frame, double sceneEnd)
    {
        if (frame is null)
        {
            return;
        }

        foreach (var note in look.Notes.Where(note => note.Number == scene.Number))
        {
            var wanted = Words(note.Step);
            if (scene.Steps.FirstOrDefault(step => Words(step.Text) == wanted) is not { } step
                || scene.Interactions?.FirstOrDefault(interaction => !interaction.Bounds.IsEmpty && interaction.At >= step.Start - 0.1 && interaction.At <= step.End + 0.5) is not { } action)
            {
                continue;
            }

            // Before the action the control is on screen; after it, a post or a link may have taken it away.
            draw.Note(frame.Box(action.Bounds), Math.Max(step.Start, action.At - NoteBefore), Math.Min(sceneEnd, action.At + NoteAfter), note.Text);
        }

        static string Words(string text) => string.Join(' ', text.Split((char[])[' ', '\t'], StringSplitOptions.RemoveEmptyEntries)).ToUpperInvariant();
    }

    /// <summary>An <c>#RRGGBB</c> colour as ASS writes it: <c>&amp;HBBGGRR&amp;</c>.</summary>
    /// <param name="color">The colour.</param>
    public static string AssColor(string color)
    {
        if (!BddTouchMarks.IsColor(color))
        {
            throw new ArgumentException($"'{color}' is not a colour: #RRGGBB.", nameof(color));
        }

        var text = color.Trim();
        return $"&H{text[5..7]}{text[3..5]}{text[1..3]}&".ToUpperInvariant();
    }

    /// <summary>Where a box of a scene's driver coordinates lands in the composed picture; null when the scene has no size.</summary>
    /// <param name="scene">The scene.</param>
    /// <param name="box">The box, as the driver reported it.</param>
    /// <param name="width">The composed video's width.</param>
    /// <param name="height">The composed video's height.</param>
    internal static BddBox? InFrame(BddSceneTimeline scene, BddBox box, int width, int height)
    {
        if (Frame.Of(scene, width, height) is not { } frame)
        {
            return null;
        }

        var (x, y, w, h) = frame.Box(box);
        return new BddBox((int)Math.Round(x), (int)Math.Round(y), (int)Math.Round(w), (int)Math.Round(h));
    }

    // A recording's marks where its picture stands in a compared scene's: fitted into its box as the composer fits a
    // scene into the frame, so the marks are in the made picture's own pixels. A mark on what a crop cut away goes.
    internal static IReadOnlyList<BddTimedInteraction> InBox(BddSceneTimeline scene, BddBox box, Func<double, double> at, bool keys)
    {
        var placed = new List<BddTimedInteraction>();
        if (Frame.Of(scene, box.Width, box.Height) is not { } frame)
        {
            return placed;
        }

        BddSpot Spot(BddSpot spot)
        {
            var (x, y) = frame.Point(spot.X, spot.Y);
            return new BddSpot(box.X + (int)Math.Round(x), box.Y + (int)Math.Round(y));
        }

        foreach (var interaction in scene.Interactions ?? [])
        {
            if (interaction.Kind == InteractionKind.Key)
            {
                if (keys)
                {
                    placed.Add(interaction with { At = at(interaction.At) });
                }

                continue;
            }

            if (interaction.Bounds.IsEmpty)
            {
                continue;
            }

            var (x, y, width, height) = frame.Box(interaction.Bounds);
            if (!frame.Shows(x + (width / 2), y + (height / 2)))
            {
                continue;
            }

            placed.Add(interaction with
            {
                At = at(interaction.At),
                Bounds = new BddBox(box.X + (int)Math.Round(x), box.Y + (int)Math.Round(y), Math.Max(1, (int)Math.Round(width)), Math.Max(1, (int)Math.Round(height))),
                From = interaction.From is { } from ? Spot(from) : null,
                To = interaction.To is { } to ? Spot(to) : null,
            });
        }

        return placed;
    }

    // Where a scene's driver coordinates land in the composed frame: through the area its video
    // shows, then scaled and padded to the composed size as the composer does.
    private sealed record Frame(double OffsetX, double OffsetY, double ScaleX, double ScaleY, double SourceX, double SourceY, int Width, int Height)
    {
        public static Frame? Of(BddSceneTimeline scene, int width, int height)
        {
            if (scene.Width <= 0 || scene.Height <= 0)
            {
                return null;
            }

            var source = scene.Source ?? new BddBox(0, 0, scene.Width, scene.Height);
            if (source.IsEmpty)
            {
                return null;
            }

            // A cropped scene shows a part of its picture, fitted as the whole would be: the mapping stays one scale and one shift.
            var (left, top, shownWidth, shownHeight) = scene.Crop?.Pixels(scene.Width, scene.Height) ?? (0, 0, scene.Width, scene.Height);
            var fit = Math.Min((double)width / shownWidth, (double)height / shownHeight);
            var frame = new Frame(
                (width - (shownWidth * fit)) / 2,
                (height - (shownHeight * fit)) / 2,
                (double)scene.Width / source.Width * fit,
                (double)scene.Height / source.Height * fit,
                source.X + ((double)left * source.Width / scene.Width),
                source.Y + ((double)top * source.Height / scene.Height),
                width,
                height);
            return scene.Crop is null ? frame : frame with { Shown = (frame.OffsetX, frame.OffsetY, frame.OffsetX + (shownWidth * fit), frame.OffsetY + (shownHeight * fit)) };
        }

        // What of the frame the picture fills when it is cropped: a mark on what was cut away is not drawn.
        public (double Left, double Top, double Right, double Bottom)? Shown { get; init; }

        public (double X, double Y) Point(double x, double y)
            => (OffsetX + ((x - SourceX) * ScaleX), OffsetY + ((y - SourceY) * ScaleY));

        public (double X, double Y, double Width, double Height) Box(BddBox box)
        {
            var (left, top) = Point(box.X, box.Y);
            return (left, top, box.Width * ScaleX, box.Height * ScaleY);
        }

        public bool Shows(double x, double y) => Shown is { } shown
            ? x >= shown.Left && y >= shown.Top && x <= shown.Right && y <= shown.Bottom
            : x >= 0 && y >= 0 && x <= Width && y <= Height;
    }

    private sealed class Drawing
    {
        private readonly StringBuilder _events = new();
        private readonly int _width;
        private readonly int _height;
        private readonly string _accent;
        private readonly bool _outlineOnly;
        private readonly double _r;
        private readonly double _stroke;

        public Drawing(int width, int height, string accent, bool outlineOnly)
        {
            _width = width;
            _height = height;
            _accent = accent;
            _outlineOnly = outlineOnly;
            _r = Math.Max(8, Math.Min(width, height) * 0.03);
            _stroke = Math.Max(2, _r / 8);
        }

        public int Lines { get; private set; }

        public void Mark(BddTimedInteraction interaction, Frame frame, double sceneStart, double sceneEnd)
        {
            var at = interaction.At;
            if (interaction.Kind == InteractionKind.Key)
            {
                Key(interaction.Key, Clamp(at, sceneStart, sceneEnd), sceneEnd);
                return;
            }

            if (interaction.Bounds.IsEmpty)
            {
                return;
            }

            var box = frame.Box(interaction.Bounds);
            var (cx, cy) = (box.X + (box.Width / 2), box.Y + (box.Height / 2));
            if (!frame.Shows(cx, cy))
            {
                return;
            }

            double Start(double time) => Clamp(time, sceneStart, sceneEnd);
            switch (interaction.Kind)
            {
                case InteractionKind.Tap:
                case InteractionKind.RightClick:
                    Outline(box, Start(at - PreRoll), Start(at + Ripple));
                    Tap(cx, cy, at, sceneStart, sceneEnd, ripples: 1);
                    if (interaction.Kind == InteractionKind.RightClick)
                    {
                        Label(Start(at), Start(at + ChipTime), box, "Right click");
                    }

                    break;

                case InteractionKind.DoubleTap:
                    Outline(box, Start(at - PreRoll), Start(at + DoubleTapGap + Ripple));
                    Tap(cx, cy, at, sceneStart, sceneEnd, ripples: 2);
                    break;

                case InteractionKind.LongPress:
                    var hold = Math.Max(0.5, interaction.Duration);
                    Outline(box, Start(at - PreRoll), Start(at + hold + Ripple));
                    LongPress(cx, cy, Start(at), Start(at + hold), Start(at + hold + Ripple));
                    break;

                case InteractionKind.Hover:
                    Outline(box, Start(at), Start(at + TypeTime));
                    break;

                case InteractionKind.Swipe:
                    Swipe(interaction, frame, box, at, sceneStart, sceneEnd);
                    break;

                case InteractionKind.Type:
                case InteractionKind.Clear:
                    var end = Start(at + Math.Max(TypeTime, interaction.Duration));
                    Outline(box, Start(at), end);
                    Label(Start(at), end, box, interaction.Kind == InteractionKind.Type ? "⌨" : "⌨ ⌫");
                    break;
            }
        }

        // A scene's interactions as one pointer: where it is at every moment of the scene, from its
        // first move on. It leaves for a target so as to arrive when the action runs, and stays.
        public void Pointer(IReadOnlyList<BddTimedInteraction> interactions, Frame frame, double sceneStart, double sceneEnd)
        {
            (double X, double Y)? rest = null;
            var restFrom = sceneStart;
            var free = sceneStart;
            double Start(double time) => Clamp(time, sceneStart, sceneEnd);

            foreach (var interaction in interactions)
            {
                var at = Start(interaction.At);
                if (interaction.Kind == InteractionKind.Key)
                {
                    Key(interaction.Key, at, sceneEnd);
                    continue;
                }

                if (interaction.Bounds.IsEmpty)
                {
                    continue;
                }

                var box = frame.Box(interaction.Bounds);
                var target = Aim(box);
                if (!frame.Shows(target.X, target.Y))
                {
                    continue;
                }

                var dragged = interaction is { Kind: InteractionKind.Swipe, From: not null, To: not null };
                var arrive = dragged && interaction.Duration <= 0 ? Start(at - SwipeTravel) : at;
                var first = dragged ? frame.Point(interaction.From!.X, interaction.From.Y) : target;
                var depart = Math.Min(arrive, Math.Max(rest is null ? sceneStart : free, arrive - PointerTravel));
                if (rest is { } here)
                {
                    Arrow(restFrom, depart, $"\\pos({F(here.X)},{F(here.Y)})");
                }

                Glide(rest ?? Entrance(first), first, depart, arrive, appears: rest is null);
                rest = first;
                restFrom = arrive;
                free = arrive + PointerDwell;

                switch (interaction.Kind)
                {
                    case InteractionKind.Tap:
                        Click(target, at, sceneEnd);
                        break;

                    case InteractionKind.RightClick:
                        Click(target, at, sceneEnd);
                        Label(at, Start(at + ChipTime), box, "Right click");
                        break;

                    case InteractionKind.DoubleTap:
                        Click(target, at, sceneEnd);
                        Click(target, Start(at + DoubleTapGap), sceneEnd);
                        free = at + DoubleTapGap + PointerDwell;
                        break;

                    case InteractionKind.LongPress:
                        var hold = Math.Max(0.5, interaction.Duration);
                        Ring(at, Start(at + hold), target.X, target.Y, _r * 0.45, $"\\fscx60\\fscy60\\t(0,{Ms(Start(at + hold) - at)},\\fscx200\\fscy200)");
                        Click(target, Start(at + hold), sceneEnd);
                        free = at + hold + PointerDwell;
                        break;

                    case InteractionKind.Swipe when dragged:
                        var last = frame.Point(interaction.To!.X, interaction.To.Y);
                        var release = interaction.Duration > 0 ? Start(at + interaction.Duration) : at;
                        Glide(first, last, arrive, release, appears: false);
                        rest = last;
                        restFrom = release;
                        free = release + PointerDwell;
                        break;

                    case InteractionKind.Type:
                    case InteractionKind.Clear:
                        var end = Start(at + Math.Max(TypeTime, interaction.Duration));
                        Click(target, at, sceneEnd);
                        Label(at, end, box, interaction.Kind == InteractionKind.Type ? "⌨" : "⌨ ⌫");
                        free = Math.Max(free, end);
                        break;
                }
            }

            if (rest is { } resting)
            {
                Arrow(restFrom, sceneEnd, $"\\pos({F(resting.X)},{F(resting.Y)})\\fad(0,150)");
            }
        }

        public override string ToString()
        {
            var size = Math.Max(16, Math.Round(Math.Min(_width, _height) * 0.035));
            var text = new StringBuilder()
                .Append("[Script Info]\n")
                .Append("; Touch marks drawn by Bruinet's narrator from the timeline's interactions.\n")
                .Append("ScriptType: v4.00+\n")
                .Append(CultureInfo.InvariantCulture, $"PlayResX: {_width}\nPlayResY: {_height}\n")
                .Append("ScaledBorderAndShadow: yes\nWrapStyle: 2\n\n")
                .Append("[V4+ Styles]\n")
                .Append("Format: Name, Fontname, Fontsize, PrimaryColour, SecondaryColour, OutlineColour, BackColour, Bold, Italic, Underline, StrikeOut, ScaleX, ScaleY, Spacing, Angle, BorderStyle, Outline, Shadow, Alignment, MarginL, MarginR, MarginV, Encoding\n")
                .Append("Style: Mark,Arial,20,&H00FFFFFF,&H00FFFFFF,&H00000000,&H00000000,0,0,0,0,100,100,0,0,1,0,0,5,0,0,0,1\n")
                .Append(CultureInfo.InvariantCulture, $"Style: Chip,Segoe UI Symbol,{size},&H00FFFFFF,&H00FFFFFF,{Opaque(_accent)},&H64000000,1,0,0,0,100,100,0,0,3,{Math.Round(size / 3)},0,3,24,24,24,1\n\n")
                .Append(CultureInfo.InvariantCulture, $"Style: Keys,Segoe UI,{Math.Round(size * 1.5)},&H00FFFFFF,&H00FFFFFF,&H00202020,&H64000000,1,0,0,0,100,100,1,0,3,{Math.Round(size / 2)},0,2,24,24,{Math.Round(size * 1.6)},1\n\n")
                .Append(CultureInfo.InvariantCulture, $"Style: Note,Segoe UI,{Math.Round(size * 1.1)},&H00FFFFFF,&H00FFFFFF,{Opaque(_accent)},&H64000000,1,0,0,0,100,100,0,0,3,{Math.Round(size / 3)},0,2,24,24,24,1\n\n")
                .Append(CultureInfo.InvariantCulture, $"Style: Lower,Segoe UI,{Math.Round(size * 1.3)},&H00FFFFFF,&H00FFFFFF,&H30202020,&H64000000,1,0,0,0,100,100,0,0,3,{Math.Round(size / 2)},0,1,24,24,24,1\n\n")
                .Append("[Events]\n")
                .Append("Format: Layer, Start, End, Style, Name, MarginL, MarginR, MarginV, Effect, Text\n")
                .Append(_events);
            return text.ToString();
        }

        // A ring closes onto the point before the tap; then a dot and a ripple, twice for a double tap.
        private void Tap(double x, double y, double at, double sceneStart, double sceneEnd, int ripples)
        {
            if (_outlineOnly)
            {
                return;
            }

            var closing = Clamp(at - PreRoll, sceneStart, sceneEnd);
            var closeMs = Ms(at - closing);
            Ring(closing, Clamp(at, sceneStart, sceneEnd), x, y, _r, $"\\fscx220\\fscy220\\t(0,{closeMs},\\fscx100\\fscy100)");
            for (var index = 0; index < ripples; index++)
            {
                var time = at + (index * DoubleTapGap);
                var start = Clamp(time, sceneStart, sceneEnd);
                var end = Clamp(time + Ripple, sceneStart, sceneEnd);
                Dot(start, end, x, y, _r * 0.45, $"\\fad(0,{Ms(Ripple / 2)})");
                Ring(start, end, x, y, _r, $"\\t(0,{Ms(Ripple)},\\fscx250\\fscy250\\alpha&HFF&)");
            }
        }

        // The dot holds while a ring grows round it; then the ripple.
        private void LongPress(double x, double y, double start, double release, double end)
        {
            if (_outlineOnly)
            {
                return;
            }

            Dot(start, end, x, y, _r * 0.45, $"\\fad(0,{Ms(Ripple / 2)})");
            Ring(start, release, x, y, _r, $"\\fscx60\\fscy60\\t(0,{Ms(release - start)},\\fscx160\\fscy160)");
            Ring(release, end, x, y, _r * 1.6, $"\\t(0,{Ms(end - release)},\\fscx180\\fscy180\\alpha&HFF&)");
        }

        // A dot travels from where the swipe starts to where it ends, with a fading trail, and an
        // arrow shows at the end. A bridge's swipe is instant, so the travel ends when it runs.
        private void Swipe(BddTimedInteraction interaction, Frame frame, (double X, double Y, double Width, double Height) box, double at, double sceneStart, double sceneEnd)
        {
            double Start(double time) => Clamp(time, sceneStart, sceneEnd);
            if (_outlineOnly || interaction.From is not { } from || interaction.To is not { } to)
            {
                Outline(box, Start(at - PreRoll), Start(at + Ripple));
                return;
            }

            var (x1, y1) = frame.Point(from.X, from.Y);
            var (x2, y2) = frame.Point(to.X, to.Y);
            var (begin, finish) = interaction.Duration > 0
                ? (at, at + interaction.Duration)
                : (at - SwipeTravel, at);
            for (var trail = 3; trail >= 0; trail--)
            {
                var delay = trail * 0.04;
                var start = Start(begin + delay);
                var end = Start(finish + delay + 0.15);
                var travel = Ms(finish - begin);
                var alpha = trail == 0 ? "\\alpha&H00&" : $"\\alpha&H{0x40 + (trail * 0x30):X2}&";
                var radius = _r * (trail == 0 ? 0.5 : 0.4 - (trail * 0.05));
                Shape(start, end, $"\\move({F(x1)},{F(y1)},{F(x2)},{F(y2)},0,{travel}){alpha}\\fad(0,150)", Circle(radius), fill: true);
            }

            var angle = Math.Atan2(-(y2 - y1), x2 - x1) * 180 / Math.PI;
            Shape(Start(finish), Start(finish + 0.35), $"\\pos({F(x2)},{F(y2)})\\org({F(x2)},{F(y2)})\\frz{F(angle)}\\fad(0,150)", Arrow(_r * 1.4), fill: true);
        }

        // Where the pointer's tip goes on a target: its middle, a little low, so the arrow's body
        // falls below the text and not across it.
        private (double X, double Y) Aim((double X, double Y, double Width, double Height) box)
            => (box.X + (box.Width / 2), box.Y + (box.Height / 2) + Math.Min(box.Height * 0.2, _r * 0.3));

        // Where the pointer comes from when a scene has not shown it yet: the middle of the frame, or
        // from below right of a target that is in the middle.
        private (double X, double Y) Entrance((double X, double Y) target)
        {
            var (x, y) = (_width / 2d, _height / 2d);
            var near = Math.Min(_width, _height) * 0.15;
            return Math.Abs(target.X - x) < near && Math.Abs(target.Y - y) < near
                ? (Math.Min(_width - _r, target.X + (_width * 0.2)), Math.Min(_height - _r, target.Y + (_height * 0.2)))
                : (x, y);
        }

        // Fast, then slow: two straight moves, the first covering most of the way in less than half the time.
        private void Glide((double X, double Y) from, (double X, double Y) to, double start, double end, bool appears)
        {
            if (end <= start)
            {
                return;
            }

            var middle = start + ((end - start) * 0.45);
            var (mx, my) = (from.X + ((to.X - from.X) * 0.72), from.Y + ((to.Y - from.Y) * 0.72));
            Arrow(start, middle, $"\\move({F(from.X)},{F(from.Y)},{F(mx)},{F(my)},0,{Ms(middle - start)}){(appears ? "\\fad(150,0)" : string.Empty)}");
            Arrow(middle, end, $"\\move({F(mx)},{F(my)},{F(to.X)},{F(to.Y)},0,{Ms(end - middle)})");
        }

        // A click: a small ring opens from the pointer's tip, in the accent.
        private void Click((double X, double Y) at, double time, double sceneEnd)
            => Ring(time, Math.Min(sceneEnd, time + Ripple), at.X, at.Y, _r * 0.45, $"\\t(0,{Ms(Ripple)},\\fscx260\\fscy260\\alpha&HFF&)");

        // The pointer: a white arrow with a dark edge and a soft shadow, its tip on the point. Drawn
        // from its tip down and right, and placed by its top-left corner (\an7), which is the tip.
        private void Arrow(double start, double end, string placement)
        {
            if (end <= start)
            {
                return;
            }

            var h = _r * 1.25;
            var drawing = string.Create(CultureInfo.InvariantCulture,
                $"m 0 0 l 0 {F(h * 0.85)} l {F(h * 0.22)} {F(h * 0.66)} l {F(h * 0.37)} {F(h)} l {F(h * 0.5)} {F(h * 0.94)} l {F(h * 0.36)} {F(h * 0.61)} l {F(h * 0.62)} {F(h * 0.61)}");
            Event(5, start, end, $"{{\\an7\\p1\\1c&HFFFFFF&\\1a&H00&\\3c&H000000&\\3a&H00&\\4c&H000000&\\4a&H90&\\bord{F(_stroke * 0.6)}\\shad{F(_stroke * 0.8)}{placement}}}{drawing}");
        }

        private void Outline((double X, double Y, double Width, double Height) box, double start, double end)
        {
            var (w, h) = (box.Width + (_stroke * 4), box.Height + (_stroke * 4));
            var drawing = string.Create(CultureInfo.InvariantCulture, $"m 0 0 l {F(w)} 0 l {F(w)} {F(h)} l 0 {F(h)}");
            Shape(start, end, $"\\pos({F(box.X + (box.Width / 2))},{F(box.Y + (box.Height / 2))})\\fad(80,150)", drawing, fill: false, thin: true);
        }

        private void Ring(double start, double end, double x, double y, double radius, string effect)
            => Shape(start, end, $"\\pos({F(x)},{F(y)}){effect}", Circle(radius), fill: false);

        private void Dot(double start, double end, double x, double y, double radius, string effect)
            => Shape(start, end, $"\\pos({F(x)},{F(y)}){effect}", Circle(radius), fill: true);

        // One shape, three layers: a dark halo, a white stroke, the accent on top.
        private void Shape(double start, double end, string placement, string drawing, bool fill, bool thin = false)
        {
            if (end <= start)
            {
                return;
            }

            var stroke = thin ? _stroke * 0.75 : _stroke;
            var fillAlpha = fill ? "&H00&" : "&HFF&";
            // The placement last: its alpha and its animations act on the colours set before it.
            Event(0, start, end, $"{{\\an5\\p1\\1c&H000000&\\1a{(fill ? "&H70&" : "&HFF&")}\\3c&H000000&\\3a&H70&\\bord{F(stroke * 3)}\\shad0{placement}}}{drawing}");
            Event(1, start, end, $"{{\\an5\\p1\\1c&HFFFFFF&\\1a{fillAlpha}\\3c&HFFFFFF&\\bord{F(stroke * 2)}\\shad0{placement}}}{drawing}");
            Event(2, start, end, $"{{\\an5\\p1\\1c{_accent}\\1a{fillAlpha}\\3c{_accent}\\bord{F(stroke)}\\shad0{placement}}}{drawing}");
        }

        // A key: a chip in the corner for one a phone has (Enter, Back, Menu); a keyboard shortcut as
        // its keys, large, at the bottom in the middle, long enough to read.
        private void Key(string? key, double start, double sceneEnd)
        {
            if (IsShortcut(key))
            {
                var end = Math.Min(sceneEnd, start + ShortcutTime);
                if (end > start)
                {
                    Event(4, start, end, $"{{\\fad(80,250)}}{Escape(ShortcutText(key!))}", style: "Keys");
                }

                return;
            }

            Chip(start, Math.Min(sceneEnd, start + ChipTime), KeyText(key));
        }

        // Focus: the picture round the target goes dark for as long as the action is looked at, as four
        // shades that leave the target and a little room round it as they are.
        public void Dim(BddTimedInteraction interaction, Frame frame, double sceneStart, double sceneEnd)
        {
            if (interaction.Kind is InteractionKind.Key or InteractionKind.Swipe or InteractionKind.Hover || interaction.Bounds.IsEmpty)
            {
                return;
            }

            var box = frame.Box(interaction.Bounds);
            if (!frame.Shows(box.X + (box.Width / 2), box.Y + (box.Height / 2)))
            {
                return;
            }

            var room = _r * 0.6;
            var (left, top) = (Math.Max(0, box.X - room), Math.Max(0, box.Y - room));
            var (right, bottom) = (Math.Min(_width, box.X + box.Width + room), Math.Min(_height, box.Y + box.Height + room));
            var start = Clamp(interaction.At - 0.35, sceneStart, sceneEnd);
            var end = Clamp(interaction.At + Math.Max(0.9, interaction.Duration + 0.5), sceneStart, sceneEnd);
            Shade(0, 0, _width, top, start, end);
            Shade(0, bottom, _width, _height - bottom, start, end);
            Shade(0, top, left, bottom - top, start, end);
            Shade(right, top, _width - right, bottom - top, start, end);
        }

        private void Shade(double x, double y, double width, double height, double start, double end)
        {
            if (width < 1 || height < 1 || end <= start)
            {
                return;
            }

            Event(0, start, end, $"{{\\an7\\p1\\pos({F(x)},{F(y)})\\1c&H000000&\\1a&H78&\\bord0\\shad0\\fad(220,320)}}m 0 0 l {F(width)} 0 l {F(width)} {F(height)} l 0 {F(height)}");
        }

        // In the top-right corner while a stretch plays faster or slower: how many times.
        public void Faster(BddSpedSpan span)
        {
            if (span.Speed <= BddSceneSpeed.Cut || span.End <= span.Start)
            {
                return;
            }

            var times = span.Speed.ToString("0.##", CultureInfo.InvariantCulture);
            var sign = span.Speed < 1 ? "▶" : "▶▶";
            Event(3, span.Start, span.End, $"{{\\an9\\pos({F(_width - 24)},24)\\fad(80,150)}}{sign} {times}×", style: "Chip");
        }

        // A callout: its text above the control (below it near the top), and a line from the text to the control.
        public void Note((double X, double Y, double Width, double Height) box, double start, double end, string text)
        {
            if (end <= start)
            {
                return;
            }

            var below = box.Y < _height * 0.2;
            var x = Math.Clamp(box.X + (box.Width / 2), _width * 0.1, _width * 0.9);
            var gap = Math.Round(_height * 0.06);
            var (lineFrom, lineTo) = below ? (box.Y + box.Height, box.Y + box.Height + gap) : (box.Y - gap, box.Y);
            var textY = below ? lineTo : lineFrom;
            Event(6, start, end, $"{{\\an7\\p1\\pos(0,0)\\1c{_accent}\\bord0\\shad0\\fad(200,250)}}m {F(box.X + (box.Width / 2) - 1.5)} {F(lineFrom)} l {F(box.X + (box.Width / 2) + 1.5)} {F(lineFrom)} l {F(box.X + (box.Width / 2) + 1.5)} {F(lineTo)} l {F(box.X + (box.Width / 2) - 1.5)} {F(lineTo)}");
            Event(7, start, end, $"{{\\an{(below ? 8 : 2)}\\pos({F(x)},{F(textY)})\\fad(200,250)}}{Escape(text)}", style: "Note");
        }

        // A lower third: a line along the bottom-left of a recorded scene, in and out with a fade.
        public void Lower(double start, double end, string text)
        {
            var (from, to) = (start + 0.3, end - 0.3);
            if (to > from)
            {
                Event(5, from, to, $"{{\\an1\\pos({F(_width * 0.04)},{F(_height * 0.93)})\\fad(300,300)}}{Escape(text)}", style: "Lower");
            }
        }

        // In the top-left corner while a step runs: which step of how many.
        public void Counter(double start, double end, int step, int steps)
        {
            if (end > start)
            {
                Event(5, start, end, $"{{\\an7\\pos(24,24)}}Step {step} of {steps}", style: "Chip");
            }
        }

        // A chip in the bottom-right corner: Enter, Back, Menu.
        private void Chip(double start, double end, string text)
        {
            if (end > start)
            {
                Event(3, start, end, $"{{\\fad(80,150)}}{Escape(text)}", style: "Chip");
            }
        }

        // A chip at the target's top-right corner: the keyboard while typing, "Right click".
        private void Label(double start, double end, (double X, double Y, double Width, double Height) box, string text)
        {
            if (end <= start)
            {
                return;
            }

            var x = Math.Min(_width - 4, box.X + box.Width);
            var y = Math.Max(4, box.Y);
            Event(3, start, end, $"{{\\an3\\pos({F(x)},{F(y)})\\fad(80,150)}}{Escape(text)}", style: "Chip");
        }

        private void Event(int layer, double start, double end, string text, string style = "Mark")
        {
            _events.Append(CultureInfo.InvariantCulture, $"Dialogue: {layer},{Time(start)},{Time(end)},{style},,0,0,0,,{text}\n");
            Lines++;
        }

        // A shortcut is more than one key: held with another (+) or pressed after another (,).
        private static bool IsShortcut(string? key)
            => key is { Length: > 2 } && (key.Contains('+', StringComparison.Ordinal) || key.Contains(',', StringComparison.Ordinal))
               || key is { Length: 2 or 3 } function && function[0] == 'F' && function[1..].All(char.IsAsciiDigit);

        // Ctrl+K, Ctrl+C as it reads on screen: the keys of a press set apart, the presses further apart.
        private static string ShortcutText(string key)
            => string.Join("   then   ", key.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                .Select(press => string.Join("  +  ", press.Split('+', StringSplitOptions.TrimEntries))));

        private static string KeyText(string? key) => key switch
        {
            "Enter" => "⏎ Enter",
            "Back" => "← Back",
            "Menu" => "☰ Menu",
            "Tab" => "⇥ Tab",
            "Submit" => "⏎ Submit",
            null => "Key",
            _ => key,
        };

        // The style's colour: &H00BBGGRR, opaque.
        private static string Opaque(string accent) => "&H00" + accent[2..^1];

        private static string Escape(string text) => text.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("{", "\\{", StringComparison.Ordinal);

        // libass boxes a drawing from (0, 0) to its furthest point, and \an5 puts that box's centre on
        // \pos: so every shape is drawn in positive coordinates, symmetric in its box, to be centred
        // on its point and to scale round it.

        // A circle in a 2r box, from four Bezier arcs.
        private static string Circle(double r)
        {
            var k = r * 0.5523;
            var (a, b, c, d) = (r - k, r + k, 2 * r, r);
            return string.Create(CultureInfo.InvariantCulture,
                $"m {F(d)} 0 b {F(b)} 0 {F(c)} {F(a)} {F(c)} {F(d)} b {F(c)} {F(b)} {F(b)} {F(c)} {F(d)} {F(c)} b {F(a)} {F(c)} 0 {F(b)} 0 {F(d)} b 0 {F(a)} {F(a)} 0 {F(d)} 0");
        }

        // An arrowhead pointing right in a square box; turned with \frz.
        private static string Arrow(double size)
            => string.Create(CultureInfo.InvariantCulture, $"m 0 0 l {F(size)} {F(size / 2)} l 0 {F(size)} l {F(size / 4)} {F(size / 2)}");

        private static int Ms(double seconds) => (int)Math.Round(Math.Max(0, seconds) * 1000);
    }

    private static double Clamp(double time, double start, double end) => Math.Min(Math.Max(time, start), end);

    private static string F(double value) => Math.Round(value, 1).ToString("0.#", CultureInfo.InvariantCulture);

    // ASS times: h:mm:ss.cc.
    private static string Time(double seconds)
    {
        var time = TimeSpan.FromSeconds(Math.Max(0, seconds));
        return string.Create(CultureInfo.InvariantCulture, $"{(int)time.TotalHours}:{time.Minutes:00}:{time.Seconds:00}.{time.Milliseconds / 10:00}");
    }
}
