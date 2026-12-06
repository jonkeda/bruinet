using System.Globalization;

namespace Bruinet.Narrator;

/// <summary>
/// A reel (AD-047): one video joined from slides and the kept scenes of several suites' video scripts,
/// all in one voice. Written as a <c>*.reel.md</c> file.
/// </summary>
/// <param name="FilePath">The reel file.</param>
/// <param name="Title">The video's title, from <c># Reel:</c>.</param>
/// <param name="Voice">The voice every part must be recorded in.</param>
/// <param name="Beat">The wait after a slide's line; null for the default.</param>
/// <param name="Parts">The slides and scene sets, in order.</param>
public sealed record BddReel(string FilePath, string? Title, string? Voice, TimeSpan? Beat, IReadOnlyList<BddReelPart> Parts)
{
    /// <summary>A reel file's extension.</summary>
    public const string Extension = ".reel.md";

    /// <summary>How a cloud voice says the slides' lines; null for none.</summary>
    public string? Instructions { get; init; }
}

/// <summary>One part of a reel: a slide, or every kept scene of a video script.</summary>
/// <param name="Line">The part's heading line.</param>
public sealed record BddReelPart(int Line)
{
    /// <summary>The slide; null for a scene set.</summary>
    public BddVideoScene? Slide { get; init; }

    /// <summary>The suite folder, as written; null for a slide.</summary>
    public string? Suite { get; init; }

    /// <summary>The video script's file, as written; null for a slide.</summary>
    public string? Script { get; init; }

    /// <summary>The suite's Recordings folder when not its default (<see cref="BddRecordings.DefaultFolder"/>); null for the default.</summary>
    public string? Recordings { get; init; }

    /// <summary>
    /// Another Recordings folder with the same script's kept scenes (<c>Beside</c>): each scene is shown beside
    /// its namesake there, the part's own recording on the left. Null for the scenes alone.
    /// </summary>
    public string? Beside { get; init; }

    /// <summary>The most Recordings folders <see cref="Beside"/> names: with the part's own, four pictures in a grid.</summary>
    public const int MostBeside = 3;

    /// <summary>The Recordings folders a <c>Beside</c> value names, with a semicolon between.</summary>
    /// <param name="beside">The value.</param>
    public static IReadOnlyList<string> BesideFolders(string beside)
        => beside.Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);

    /// <summary>What stands above the pictures (<c>Labels</c>, a name for each with a comma between); null for none.</summary>
    public string? Labels { get; init; }
}

/// <summary>A parsed reel and what is wrong with its form.</summary>
/// <param name="Reel">The reel; null when it has no <c># Reel:</c> title.</param>
/// <param name="Diagnostics">Problems, at their lines.</param>
public sealed record BddReelParse(BddReel? Reel, IReadOnlyList<BddDiagnostic> Diagnostics)
{
    /// <summary>Whether the reel has no errors.</summary>
    public bool Success => Reel is not null && Diagnostics.All(diagnostic => diagnostic.Severity != BddDiagnosticSeverity.Error);
}

/// <summary>
/// Reads a reel: <c># Reel: title</c>, a <c>Field | Value</c> table (Voice, Instructions, Beat), then
/// <c>## Slide: title</c> sections as in a video script and <c>## Scenes: suite › script</c> lines,
/// each with an optional <c>| Recordings | folder |</c> row.
/// </summary>
public static class BddReelParser
{
    /// <summary>The reel has no <c># Reel:</c> title.</summary>
    public const string NoTitleCode = "VID050";

    /// <summary>The reel names no Voice.</summary>
    public const string NoVoiceCode = "VID051";

    /// <summary>A <c>## Scenes:</c> line is not <c>suite › script</c>.</summary>
    public const string BadScenesCode = "VID052";

    /// <summary>The reel has no parts.</summary>
    public const string NoPartsCode = "VID053";

    private const string TitlePrefix = "# Reel:";
    private const string ScenesPrefix = "## Scenes:";
    private const string RecordingsField = "Recordings";

    /// <summary>Parses <paramref name="text"/>, the content of <paramref name="filePath"/>.</summary>
    /// <param name="text">The reel's text.</param>
    /// <param name="filePath">The reel's path, for the diagnostics.</param>
    public static BddReelParse Parse(string text, string filePath)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(filePath);
        var reader = new Reader(filePath);
        var lines = text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        for (var index = 0; index < lines.Length; index++)
        {
            reader.Line(lines[index].Trim(), index + 1);
        }

        return reader.End();
    }

    // The reel read so far: its fields, its finished parts and the part being read.
    private sealed class Reader(string filePath)
    {
        private readonly List<BddDiagnostic> _diagnostics = [];
        private readonly List<BddReelPart> _parts = [];
        private string? _title;
        private string? _voice;
        private string? _instructions;
        private TimeSpan? _beat;
        private BddSlideSection? _slide;
        private BddReelPart? _scenes;

        public void Line(string line, int number)
        {
            if (line.StartsWith(TitlePrefix, StringComparison.OrdinalIgnoreCase) && _title is null)
            {
                _title = line[TitlePrefix.Length..].Trim();
            }
            else if (line.StartsWith(BddVideoScriptParser.SlidePrefix, StringComparison.OrdinalIgnoreCase))
            {
                Finish();
                _slide = new BddSlideSection(line[BddVideoScriptParser.SlidePrefix.Length..].Trim(), number);
            }
            else if (line.StartsWith(ScenesPrefix, StringComparison.OrdinalIgnoreCase))
            {
                Finish();
                _scenes = ScenesPart(line[ScenesPrefix.Length..], number, Report);
            }
            else if (line.StartsWith('#'))
            {
                Finish();
            }
            else if (line.StartsWith('|'))
            {
                TableRow(line, number);
            }
            else
            {
                SlideText(_slide, line);
            }
        }

        public BddReelParse End()
        {
            Finish();
            if (_title is null)
            {
                Report(BddDiagnosticSeverity.Error, NoTitleCode, "A reel starts with '# Reel: <title>'.", 1);
                return new BddReelParse(null, _diagnostics);
            }

            if (_voice is null)
            {
                Report(BddDiagnosticSeverity.Error, NoVoiceCode, "A reel names its Voice in a '| Voice | <name> |' row: every part must be recorded in it.", 1);
            }

            if (_parts.Count == 0)
            {
                Report(BddDiagnosticSeverity.Error, NoPartsCode, "A reel has '## Slide:' or '## Scenes:' parts.", 1);
            }

            return new BddReelParse(new BddReel(filePath, _title, _voice, _beat, _parts) { Instructions = _instructions }, _diagnostics);
        }

        private void Report(BddDiagnosticSeverity severity, string code, string message, int line)
            => _diagnostics.Add(new BddDiagnostic(severity, code, message, new BddSourceLocation(filePath, line)));

        private void Finish()
        {
            if (_slide is not null)
            {
                _parts.Add(new BddReelPart(_slide.Line) { Slide = BddVideoScriptParser.SlideScene(_slide, Report) });
                _slide = null;
            }

            if (_scenes is not null)
            {
                _parts.Add(_scenes);
                _scenes = null;
            }
        }

        private void TableRow(string line, int number)
        {
            var cells = BddVideoScriptParser.Cells(line);
            if (cells.All(cell => cell.Length > 0 && cell.All(character => character is '-' or ':')))
            {
                return;
            }

            if (_slide is not null)
            {
                _slide.Row(cells, number, Report);
            }
            else if (_scenes is not null)
            {
                _scenes = ScenesRow(_scenes, cells, number, Report);
            }
            else if (_parts.Count == 0)
            {
                ReadField(cells, number);
            }
        }

        private void ReadField(IReadOnlyList<string> cells, int number)
        {
            if (cells.Count < 2 || cells[0].Equals("Field", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            var value = cells[1].Length > 0 ? cells[1] : null;
            switch (cells[0].ToLowerInvariant())
            {
                case "voice":
                    _voice = value;
                    break;
                case "instructions":
                    _instructions = value;
                    break;
                case "beat" when int.TryParse(cells[1], NumberStyles.None, CultureInfo.InvariantCulture, out var milliseconds):
                    _beat = TimeSpan.FromMilliseconds(milliseconds);
                    break;
                case "beat":
                    Report(BddDiagnosticSeverity.Error, BddVideoScriptParser.BadValueCode, $"Beat is the milliseconds to wait after a slide's line, a whole number: not '{cells[1]}'.", number);
                    break;
                default:
                    Report(BddDiagnosticSeverity.Warning, BddVideoScriptParser.UnknownFieldCode, $"'{cells[0]}' is not a reel field: Voice, Instructions and Beat are.", number);
                    break;
            }
        }
    }

    private static BddReelPart ScenesRow(BddReelPart scenes, IReadOnlyList<string> cells, int number, Action<BddDiagnosticSeverity, string, string, int> report)
    {
        if (cells.Count >= 2 && cells[0].Equals(RecordingsField, StringComparison.OrdinalIgnoreCase))
        {
            return scenes with { Recordings = cells[1].Length > 0 ? cells[1] : null };
        }

        if (cells.Count >= 2 && cells[0].Equals("Beside", StringComparison.OrdinalIgnoreCase))
        {
            if (BddReelPart.BesideFolders(cells[1]).Count > BddReelPart.MostBeside)
            {
                report(BddDiagnosticSeverity.Error, BddVideoScriptParser.BadValueCode, $"Beside is at most {BddReelPart.MostBeside} Recordings folders with a semicolon between: four pictures are the most a picture shows. Not '{cells[1]}'.", number);
            }

            return scenes with { Beside = cells[1].Length > 0 ? cells[1] : null };
        }

        if (cells.Count >= 2 && cells[0].Equals("Labels", StringComparison.OrdinalIgnoreCase))
        {
            var count = cells[1].Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).Length;
            var pictures = 1 + (scenes.Beside is { } beside ? BddReelPart.BesideFolders(beside).Count : 1);
            if (count != pictures)
            {
                report(BddDiagnosticSeverity.Error, BddVideoScriptParser.BadValueCode, $"Labels is a name for each picture, {pictures} with a comma between, the part's own first: not '{cells[1]}'.", number);
            }

            return scenes with { Labels = cells[1] };
        }

        if (!cells[0].Equals("Field", StringComparison.OrdinalIgnoreCase))
        {
            report(BddDiagnosticSeverity.Warning, BddVideoScriptParser.UnknownFieldCode, $"'{cells[0]}' is not a Scenes field: Recordings, Beside and Labels are.", number);
        }

        return scenes;
    }

    private static void SlideText(BddSlideSection? slide, string line)
    {
        if (slide is null)
        {
            return;
        }

        if (line.Length == 0)
        {
            slide.Blank();
        }
        else
        {
            slide.Text(line);
        }
    }

    // "suite › script", or "suite > script".
    private static BddReelPart? ScenesPart(string text, int number, Action<BddDiagnosticSeverity, string, string, int> report)
    {
        var split = text.IndexOf('›', StringComparison.Ordinal);
        split = split < 0 ? text.IndexOf('>', StringComparison.Ordinal) : split;
        var suite = split < 0 ? string.Empty : text[..split].Trim();
        var script = split < 0 ? string.Empty : text[(split + 1)..].Trim();
        if (suite.Length == 0 || script.Length == 0)
        {
            report(BddDiagnosticSeverity.Error, BadScenesCode, $"A Scenes part is '## Scenes: <suite folder> › <script file>': not '{text.Trim()}'.", number);
            return null;
        }

        return new BddReelPart(number) { Suite = suite, Script = script };
    }
}
