using System.Globalization;
using System.Xml.Linq;

namespace Bruinet.Narrator;

/// <summary>
/// What a slide shows once its files are read: the table, the numbers, the lines of a file, or a command
/// and its output. One place reads them, for the page, the check and the slide's length.
/// </summary>
internal sealed record BddSlideContent
{
    /// <summary>Before the command starts to be typed.</summary>
    public static readonly TimeSpan TypingStart = TimeSpan.FromSeconds(0.9);

    /// <summary>Between the command and its first line of output.</summary>
    public static readonly TimeSpan OutputStart = TimeSpan.FromSeconds(0.5);

    /// <summary>Between two lines of output.</summary>
    public static readonly TimeSpan OutputStep = TimeSpan.FromSeconds(0.12);

    /// <summary>The most characters of a line that are shown; the rest is an ellipsis.</summary>
    public const int MaxLineLength = 124;

    public IReadOnlyList<string> Columns { get; init; } = [];

    public IReadOnlyList<IReadOnlyList<string>> Rows { get; init; } = [];

    public int MaxColumns { get; init; } = BddVideoSlide.MaxColumns;

    public IReadOnlyList<BddSlideNumber> Numbers { get; init; } = [];

    /// <summary>A Change slide's lines: kept, removed and added.</summary>
    public IReadOnlyList<BddChangeLine> Changes { get; init; } = [];

    /// <summary>The lines of a File slide, or the output of a Terminal slide.</summary>
    public IReadOnlyList<BddSlideLine> Lines { get; init; } = [];

    /// <summary>When each line of a Terminal slide's output came, in seconds from the start (<see cref="BddSlideRun"/>); null for an output with no times.</summary>
    public IReadOnlyList<double>? Times { get; init; }

    /// <summary>A Terminal slide's command; null when its output names none.</summary>
    public string? Command { get; init; }

    /// <summary>What could not be read, for a warning; null when all was.</summary>
    public string? Problem { get; init; }

    /// <summary>What is left out because it does not fit, for a warning; null when all fits.</summary>
    public string? LeftOut { get; init; }

    /// <summary>The smallest letters a viewer on a phone reads, in pixels of a picture 1080 high.</summary>
    public const int LeastLetterSize = 22;

    /// <summary>The size of a file's or a terminal's letters, in pixels, so its longest line fits.</summary>
    public double LetterSize
    {
        get
        {
            var longest = Math.Max(Lines.Select(line => Cut(line.Text).Length + 6).DefaultIfEmpty(0).Max(), Cut(Command ?? string.Empty).Length + 3);
            return Math.Round(Math.Clamp(1560.0 / (Math.Max(longest, 1) * 0.6), 20, 34));
        }
    }

    /// <summary>The same, for a file that shares the slide with another.</summary>
    public double HalfLetterSize
    {
        get
        {
            var longest = Lines.Select(line => Cut(line.Text).Length + 6).DefaultIfEmpty(1).Max();
            return Math.Round(Math.Clamp(760.0 / (longest * 0.6), 16, 30));
        }
    }

    /// <summary>How high the files of a pair may be together when one stands above the other, in pixels.</summary>
    public const int StackHeight = 760;

    /// <summary>
    /// How two files share a slide: side by side when both fit half its width at a size a phone reads, else one above
    /// the other, each as wide as the slide, at the size that fits both their lines and their height.
    /// </summary>
    /// <param name="left">The first file.</param>
    /// <param name="right">The second.</param>
    public static (bool Stacked, double Left, double Right) Pair(BddSlideContent left, BddSlideContent right)
    {
        if (left.HalfLetterSize >= LeastLetterSize && right.HalfLetterSize >= LeastLetterSize)
        {
            return (false, left.HalfLetterSize, right.HalfLetterSize);
        }

        // Each line is one and a half letters high; each file has its name and its padding above and round it.
        var fits = Math.Floor(StackHeight / (((left.Lines.Count + right.Lines.Count) * 1.5) + 4));
        var size = Math.Min(Math.Min(left.LetterSize, right.LetterSize), fits);
        return (true, size, size);
    }

    /// <summary>The CSS that sets the size of a file's or a terminal's letters, so its longest line fits.</summary>
    public string FontSize => string.Create(CultureInfo.InvariantCulture, $"font-size:{LetterSize:0}px");

    /// <summary>What a viewer on a phone cannot read on the slide: letters too small, or a line cut short; null when all can be read.</summary>
    /// <param name="slide">The slide, or one side of it.</param>
    /// <param name="letters">The size its letters are drawn at; null for the size a file alone on the slide has.</param>
    public string? Unreadable(BddVideoSlide slide, double? letters = null)
    {
        if (Lines.Count == 0 || slide.Layout is not (BddSlideLayout.File or BddSlideLayout.Terminal))
        {
            return null;
        }

        var longest = Lines.MaxBy(line => line.Text.Replace("\t", "    ", StringComparison.Ordinal).Length)!;
        if (longest.Text.Replace("\t", "    ", StringComparison.Ordinal).Length > MaxLineLength)
        {
            return $"Line {longest.Number} of '{slide.Source ?? slide.Output}' on the slide '{slide.Title}' is cut at {MaxLineLength} characters: show fewer lines, or a shorter one.";
        }

        var size = letters ?? LetterSize;
        return size < LeastLetterSize
            ? string.Create(CultureInfo.InvariantCulture, $"The letters of '{slide.Source ?? slide.Output}' on the slide '{slide.Title}' are {size:0} pixels high, under the {LeastLetterSize} a phone reads, for line {longest.Number}'s {longest.Text.Length} characters: show shorter lines.")
            : null;
    }

    /// <summary>How long a moving Terminal slide takes to show all of itself.</summary>
    public TimeSpan MotionLength => TypingStart + TypingTime(Cut(Command ?? string.Empty)) + OutputStart + OutputLength + TimeSpan.FromSeconds(1);

    // The output's lines come one by one; with their times, at the moments they came, a long wait shortened.
    private TimeSpan OutputLength => Times is { Count: > 0 } times
        ? TimeSpan.FromSeconds(BddSlideRun.Shown(times)[^1].At)
        : Lines.Count * OutputStep;

    /// <summary>The time a command takes to be typed: 45 ms a character, three seconds at most.</summary>
    public static TimeSpan TypingTime(string command) => TimeSpan.FromSeconds(Math.Min(3, command.Length * 0.045));

    /// <summary>A line as it is shown: tabs as spaces, and no longer than fits.</summary>
    public static string Cut(string text)
    {
        var shown = text.Replace("\t", "    ", StringComparison.Ordinal);
        return shown.Length > MaxLineLength ? shown[..(MaxLineLength - 1)] + "…" : shown;
    }

    /// <summary>Reads what a slide shows. A file that is not there is a <see cref="Problem"/>, not an exception.</summary>
    public static BddSlideContent Of(BddVideoSlide slide, string baseFolder, BddSlideData? data = null)
    {
        var content = new BddSlideContent
        {
            Columns = data?.Columns ?? (data?.Rows is null ? slide.Columns : []),
            Rows = data?.Rows ?? slide.Rows,
        };
        try
        {
            content = slide.Layout switch
            {
                BddSlideLayout.Table when slide.Source is not null => FromTable(slide, baseFolder),
                BddSlideLayout.File => FromFile(slide, baseFolder),
                BddSlideLayout.Change => BddSlideChange.Read(slide, baseFolder),
                BddSlideLayout.Terminal => FromOutput(slide, baseFolder),
                _ => content,
            };
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            content = content with { Problem = exception.Message };
        }

        return content with { Numbers = Numbered(data?.Numbers ?? [.. content.Rows.Where(row => row.Count >= 2).Select(row => new BddSlideNumber(row[0], row[1]))], baseFolder, content, out var problem), Problem = content.Problem ?? problem };
    }

    /// <summary>What is wrong with a slide's mark once its table or lines are known; null when it marks something, or the slide has none.</summary>
    public string? MarkProblem(BddVideoSlide slide)
    {
        if (slide.Mark is not { } mark || Problem is not null)
        {
            return null;
        }

        if (mark.OfTable)
        {
            return slide.Layout != BddSlideLayout.Table ? $"The slide '{slide.Title}' marks a row or a column, and only a Table slide has them."
                : mark.RowIn(Rows) is null ? $"The slide '{slide.Title}' marks the row {mark.Row}, and its table has no such row."
                : mark.ColumnIn(Columns) is null ? $"The slide '{slide.Title}' marks the column {mark.Column}, and its table has no such column."
                : null;
        }

        return slide.Layout is not (BddSlideLayout.File or BddSlideLayout.Terminal) ? $"The slide '{slide.Title}' marks lines, and only a File or a Terminal slide has them."
            : Lines.Any(mark.Marks) ? null
            : $"The slide '{slide.Title}' marks {(mark.Text is null ? $"line {mark.From}{(mark.To != mark.From ? $" to {mark.To}" : string.Empty)}" : $"lines with \"{mark.Text}\"")}, and none of the lines it shows is one.";
    }

    private static BddSlideContent FromTable(BddVideoSlide slide, string baseFolder)
    {
        if (BddSlideData.Resolve(slide.Source!, baseFolder) is not { } path)
        {
            return new() { Problem = $"No file '{slide.Source}' for the slide '{slide.Title}'." };
        }

        return BddSlideSource.Table(BddSlideSource.Lines(path, slide.Section, slide.LineRange)) is { } table
            ? new()
            {
                Columns = table.Columns,
                Rows = table.Rows,
                MaxColumns = BddVideoSlide.MaxSourceColumns,
                LeftOut = table.Rows.Count > BddVideoSlide.MaxRows || table.Columns.Count > BddVideoSlide.MaxSourceColumns
                    ? $"The slide '{slide.Title}' has a table of {table.Rows.Count} rows and {table.Columns.Count} columns; it shows the first {BddVideoSlide.MaxRows} and {BddVideoSlide.MaxSourceColumns}."
                    : null,
            }
            : new() { Problem = $"{path} has no table{(slide.Section is null ? string.Empty : $" under '{slide.Section}'")} for the slide '{slide.Title}'." };
    }

    private static BddSlideContent FromFile(BddVideoSlide slide, string baseFolder)
    {
        if (slide.Source is null || BddSlideData.Resolve(slide.Source, baseFolder) is not { } path)
        {
            return new() { Problem = $"No file '{slide.Source}' for the slide '{slide.Title}'." };
        }

        var lines = BddSlideSource.Lines(path, slide.Section, slide.LineRange);
        return lines.Count == 0
            ? new() { Problem = $"{path} has no lines{(slide.Section is null ? string.Empty : $" under '{slide.Section}'")} for the slide '{slide.Title}'." }
            : new()
            {
                Lines = [.. lines.Take(BddVideoSlide.MaxFileLines)],
                LeftOut = lines.Count > BddVideoSlide.MaxFileLines ? $"The slide '{slide.Title}' has {lines.Count} lines; it shows the first {BddVideoSlide.MaxFileLines}. Name fewer with Lines or Section." : null,
            };
    }

    private static BddSlideContent FromOutput(BddVideoSlide slide, string baseFolder)
    {
        if (slide.Output is null || BddSlideData.Resolve(slide.Output, baseFolder) is not { } path)
        {
            return new() { Problem = $"The slide '{slide.Title}' has no Output file '{slide.Output}': a step of the run writes it, the command on its first line after '> ', so run that step before the video is made." };
        }

        var lines = BddSlideSource.Output(path).ToList();
        string? command = null;
        if (lines.Count > 0 && (lines[0].Text.StartsWith("> ", StringComparison.Ordinal) || lines[0].Text.StartsWith("$ ", StringComparison.Ordinal)))
        {
            command = lines[0].Text[2..].Trim();
            lines = [.. lines.Skip(1).SkipWhile(line => line.Text.Length == 0).Select((line, index) => new BddSlideLine(index + 1, line.Text))];
        }

        if (slide.LineRange is { } range)
        {
            lines = [.. lines.Where(line => line.Number >= range.From && line.Number <= range.To)];
        }

        // A run's lines came at known times: the first shown is at its start.
        var times = BddSlideRun.ReadTimes(path) is { } all && command is not null && lines.All(line => line.Number <= all.Count)
            ? lines.Take(BddVideoSlide.MaxOutputLines).Select(line => all[line.Number - 1]).ToList()
            : null;
        return new()
        {
            Times = times is { Count: > 0 } ? [.. times.Select(time => time - times[0])] : null,
            Command = command,
            Lines = [.. lines.Take(BddVideoSlide.MaxOutputLines)],
            LeftOut = lines.Count > BddVideoSlide.MaxOutputLines ? $"The slide '{slide.Title}' has {lines.Count} lines of output; it shows the first {BddVideoSlide.MaxOutputLines}. Name fewer with Lines." : null,
        };
    }

    // A number whose value is "file#key" is read from that file when the video is made: a JUnit file's
    // tests, passed, failed, failures, errors or skipped, or a property of a JSON object.
    private static IReadOnlyList<BddSlideNumber> Numbered(IReadOnlyList<BddSlideNumber> numbers, string baseFolder, BddSlideContent content, out string? problem)
    {
        problem = null;
        var read = new List<BddSlideNumber>();
        foreach (var number in numbers)
        {
            if (Reference(number.Value) is not var (file, key))
            {
                read.Add(number);
                continue;
            }

            try
            {
                var path = BddSlideData.Resolve(file, baseFolder) ?? throw new FileNotFoundException($"No file '{file}' for the number '{number.Label}': a step of the run writes it.");
                read.Add(number with { Value = Value(path, key) ?? throw new InvalidDataException($"{path} has no '{key}' for the number '{number.Label}'.") });
            }
            catch (Exception exception) when (exception is IOException or InvalidDataException or System.Xml.XmlException or System.Text.Json.JsonException)
            {
                problem ??= exception.Message;
            }
        }

        _ = content;
        return read;
    }

    /// <summary>Whether a slide has a number that is read from a file: such a slide is never kept.</summary>
    public static bool ReadsNumbers(BddVideoSlide slide) => slide.Layout == BddSlideLayout.Numbers && slide.Numbers.Any(number => Reference(number.Value) is not null);

    /// <summary>Whether a slide shows what a run writes (Data, Output, a number from a file): it is drawn each time the video is made, and a reel draws it again.</summary>
    public static bool ReadWhenMade(BddVideoSlide slide) => slide.Data is not null || slide.Output is not null || slide.Run is not null || ReadsNumbers(slide);

    private static (string File, string Key)? Reference(string value)
    {
        var at = value.LastIndexOf('#');
        if (at <= 0 || at == value.Length - 1)
        {
            return null;
        }

        var file = value[..at].Trim();
        return file.EndsWith(".xml", StringComparison.OrdinalIgnoreCase) || file.EndsWith(".json", StringComparison.OrdinalIgnoreCase) ? (file, value[(at + 1)..].Trim()) : null;
    }

    private static string? Value(string path, string key)
    {
        if (path.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
        {
            // A dotted key goes down the objects, and a number in it into an array: units.done, metrics.units.0.tokens.
            using var document = System.Text.Json.JsonDocument.Parse(File.ReadAllText(path));
            var value = document.RootElement;
            foreach (var part in key.Split('.'))
            {
                if (value.ValueKind == System.Text.Json.JsonValueKind.Object && value.TryGetProperty(part, out var property))
                {
                    value = property;
                }
                else if (value.ValueKind == System.Text.Json.JsonValueKind.Array && int.TryParse(part, NumberStyles.None, CultureInfo.InvariantCulture, out var index) && index < value.GetArrayLength())
                {
                    value = value[index];
                }
                else
                {
                    return null;
                }
            }

            return value.ValueKind == System.Text.Json.JsonValueKind.String ? value.GetString() : value.GetRawText();
        }

        // A JUnit file: the numbers of every test suite in it, added up.
        var suites = XDocument.Load(path).Descendants("testsuite").ToList();
        int Sum(string name) => suites.Sum(suite => int.TryParse((string?)suite.Attribute(name), NumberStyles.Integer, CultureInfo.InvariantCulture, out var count) ? count : 0);
        int? number = key.ToLowerInvariant() switch
        {
            "tests" => Sum("tests"),
            "failures" => Sum("failures"),
            "errors" => Sum("errors"),
            "skipped" => Sum("skipped"),
            "failed" => Sum("failures") + Sum("errors"),
            "passed" => Sum("tests") - Sum("failures") - Sum("errors") - Sum("skipped"),
            _ => null,
        };
        return suites.Count == 0 ? null : number?.ToString(CultureInfo.InvariantCulture);
    }
}
