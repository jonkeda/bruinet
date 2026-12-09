namespace Bruinet.Narrator;

/// <summary>Checks a slide against its layout: the parts it needs, its picture, and how much fits on it.</summary>
public static class BddSlideCheck
{
    /// <summary>A slide's layout is missing or unknown.</summary>
    public const string LayoutCode = BddSlideSection.LayoutCode;

    /// <summary>A slide lacks a part its layout needs.</summary>
    public const string MissingPartCode = "VID041";

    /// <summary>A slide's picture is not there.</summary>
    public const string NoImageCode = "VID042";

    /// <summary>A slide holds more than fits on it.</summary>
    public const string TooMuchCode = "VID043";

    /// <summary>A slide's mark names nothing of what it shows.</summary>
    public const string NoMarkCode = "VID044";

    /// <summary>A part to build is not in the picture or page, or its words are not in the slide's line (a warning).</summary>
    public const string BuildCode = "VID045";

    /// <summary>Warning: a picture the slide makes with an image model (<c>Generate</c>) is not made yet, or it is asked with a picture beside it.</summary>
    public const string GenerateCode = "VID046";

    /// <summary>An icon (<c>icon:&lt;name&gt;</c>) in a slide's lines, its table or its Mermaid source is not one Lucide has.</summary>
    public const string IconCode = "VID048";

    /// <summary>The most words a Statement slide shows: one sentence a viewer reads at a glance.</summary>
    public const int MaxStatementWords = 15;

    /// <summary>Warning: a viewer on a phone cannot read a file or an output on the slide: its letters are too small, or a line is cut.</summary>
    public const string UnreadableCode = "VID047";

    /// <summary>Reports what is wrong with <paramref name="slide"/>.</summary>
    /// <param name="slide">The slide.</param>
    /// <param name="line">The slide heading's line.</param>
    /// <param name="baseFolder">The folder of the script or reel, which the picture is relative to.</param>
    /// <param name="report">Takes a problem: its severity, code, message and line.</param>
    public static void Check(BddVideoSlide slide, int line, string baseFolder, Action<BddDiagnosticSeverity, string, string, int> report)
    {
        ArgumentNullException.ThrowIfNull(slide);
        ArgumentNullException.ThrowIfNull(report);
        void Missing(string what) => report(BddDiagnosticSeverity.Error, MissingPartCode, $"A {slide.Layout} slide needs {what}: '{slide.Title}' has none.", slide.LayoutLine);

        if (Needs(slide) is { } need)
        {
            Missing(need);
        }

        CheckBuild(slide, baseFolder, report);

        if (slide.Page is { } page && !File.Exists(Path.GetFullPath(Path.Combine(baseFolder, page))))
        {
            report(BddDiagnosticSeverity.Error, NoImageCode, $"No page '{page}' beside the file ({baseFolder}).", slide.LayoutLine);
        }

        CheckFiles(slide, baseFolder, report);

        if (slide.Image is { } image && !File.Exists(Path.GetFullPath(Path.Combine(baseFolder, image))))
        {
            report(BddDiagnosticSeverity.Error, NoImageCode, $"No picture '{image}' beside the file ({baseFolder}).", slide.ImageLine);
        }

        CheckPictures(slide, baseFolder, report);

        if (slide.Lines.Count > BddVideoSlide.MaxLines)
        {
            report(BddDiagnosticSeverity.Error, TooMuchCode, $"A slide shows at most {BddVideoSlide.MaxLines} lines: '{slide.Title}' has {slide.Lines.Count}. Split it.", line);
        }

        if (slide.Layout == BddSlideLayout.Numbers && slide.Rows.Count > BddVideoSlide.MaxNumbers)
        {
            report(BddDiagnosticSeverity.Error, TooMuchCode, $"A Numbers slide shows at most {BddVideoSlide.MaxNumbers} numbers: '{slide.Title}' has {slide.Rows.Count}.", slide.TableLine);
        }
        else if (slide.Rows.Count > BddVideoSlide.MaxRows || slide.Columns.Count > BddVideoSlide.MaxColumns)
        {
            report(BddDiagnosticSeverity.Error, TooMuchCode, $"A slide's table shows at most {BddVideoSlide.MaxRows} rows and {BddVideoSlide.MaxColumns} columns: '{slide.Title}' has {slide.Rows.Count} and {slide.Columns.Count}.", slide.TableLine);
        }
    }

    // A picture that wipes in, one to make and one it is made from; a statement short enough to read at a glance.
    private static void CheckPictures(BddVideoSlide slide, string baseFolder, Action<BddDiagnosticSeverity, string, string, int> report)
    {
        if (slide.After is { } after && slide.Layout is not (BddSlideLayout.Image or BddSlideLayout.Split))
        {
            report(BddDiagnosticSeverity.Error, MissingPartCode, $"After wipes in over the picture of an Image or Split slide: '{slide.Title}' is a {slide.Layout} slide.", slide.AfterLine);
        }
        else if (slide.After is { } shown && !File.Exists(Path.GetFullPath(Path.Combine(baseFolder, shown))))
        {
            report(BddDiagnosticSeverity.Error, NoImageCode, $"No picture '{shown}' beside the file ({baseFolder}).", slide.AfterLine);
        }

        if (slide.Generate is not null && slide.Layout is not (BddSlideLayout.Image or BddSlideLayout.Split))
        {
            report(BddDiagnosticSeverity.Error, MissingPartCode, $"Generate makes the picture of an Image or Split slide: '{slide.Title}' is a {slide.Layout} slide.", slide.GenerateLine);
        }
        else if (slide.Generate is not null && slide.Image is not null)
        {
            report(BddDiagnosticSeverity.Warning, GenerateCode, $"The slide '{slide.Title}' has an Image and a picture to Generate: it shows the Image.", slide.GenerateLine);
        }
        else if (slide.Generate is not null && BddSlideImages.PathOf(slide, baseFolder) is { } toMake && !File.Exists(toMake))
        {
            report(BddDiagnosticSeverity.Warning, GenerateCode, $"The picture of '{slide.Title}' is not made yet, so its prompt shows in its place: {BddSlideImages.HowToMake}", slide.GenerateLine);
        }

        if (slide.From is { } from && !File.Exists(Path.GetFullPath(Path.Combine(baseFolder, from))))
        {
            report(BddDiagnosticSeverity.Error, NoImageCode, $"No picture '{from}' to make '{slide.Title}' From, beside the file ({baseFolder}).", slide.GenerateLine);
        }

        CheckIcons(slide, baseFolder, report);

        if (slide.Layout == BddSlideLayout.Statement && BddVideoSlide.StatementWords(slide.Title).Count > MaxStatementWords)
        {
            report(BddDiagnosticSeverity.Warning, TooMuchCode, $"A Statement is one sentence read at a glance, at most {MaxStatementWords} words: '{slide.Title}' has {BddVideoSlide.StatementWords(slide.Title).Count}.", slide.LayoutLine);
        }
    }

    // Each icon the slide's own lines and table, or its Mermaid source, name is one Lucide has.
    private static void CheckIcons(BddVideoSlide slide, string baseFolder, Action<BddDiagnosticSeverity, string, string, int> report)
    {
        var mermaid = slide.Layout == BddSlideLayout.Diagram && BddSlideMermaid.IsSource(slide.Image) && Path.GetFullPath(Path.Combine(baseFolder, slide.Image!)) is var source && File.Exists(source)
            ? File.ReadAllText(source)
            : null;
        var own = slide.Source is null && slide.Data is null ? slide.Rows.SelectMany(row => row).Concat(slide.Columns) : [];
        foreach (var (texts, line) in new[] { (slide.Lines.Concat(own), slide.LayoutLine), ([mermaid], slide.ImageLine) })
        {
            foreach (var name in texts.SelectMany(BddSlideIcons.Named).Distinct(StringComparer.Ordinal).Where(name => !BddSlideIcons.Has(name)))
            {
                report(BddDiagnosticSeverity.Error, IconCode, $"Lucide {BddSlideIcons.Version} has no icon 'icon:{name}': its names are at {BddSlideIcons.Gallery}.", line);
            }
        }
    }

    // Each part to build is an id of the picture (a Diagram) or of the page (Html), and its words should be in the line.

    // What the slide's layout needs that it has not; null when it has it all.
    private static string? Needs(BddVideoSlide slide)
    {
        var hasTable = slide.Rows.Count > 0;
        return slide.Layout switch
        {
            BddSlideLayout.Text when slide.Lines.Count == 0 => "bullet lines (- …)",
            BddSlideLayout.Question when slide.Answer is null => "an Answer",
            BddSlideLayout.Image when slide.Image is null && slide.Generate is null => "an Image, or a picture to Generate",
            BddSlideLayout.Table when !hasTable && slide.Data is null && slide.Source is null => "a table, a Data file or a Source",
            BddSlideLayout.Change when slide.Source is null || slide.Before is null => "a Source and what it was Before",
            BddSlideLayout.File when slide.Source is null => "a Source",
            BddSlideLayout.Terminal when slide.Output is null && slide.Run is null => "an Output or a command to Run",
            BddSlideLayout.Numbers or BddSlideLayout.Chart when !hasTable && slide.Data is null => "a Label | Value table or a Data file",
            BddSlideLayout.Split when slide.Lines.Count == 0 || (slide.Image is null && slide.Generate is null) => "bullet lines and an Image, or a picture to Generate",
            BddSlideLayout.Html when slide.Page is null => "a Page",
            BddSlideLayout.Diagram when slide.Image is null || (!slide.Image.EndsWith(".svg", StringComparison.OrdinalIgnoreCase) && !BddSlideMermaid.IsSource(slide.Image)) => "an Image that is an SVG or a Mermaid source (.mmd)",
            _ => null,
        };
    }
    private static void CheckBuild(BddVideoSlide slide, string baseFolder, Action<BddDiagnosticSeverity, string, string, int> report)
    {
        if (slide.Build.Count == 0)
        {
            return;
        }

        var file = slide.Layout switch
        {
            BddSlideLayout.Diagram => slide.Image,
            BddSlideLayout.Image or BddSlideLayout.Split when slide.Image?.EndsWith(".svg", StringComparison.OrdinalIgnoreCase) == true => slide.Image,
            BddSlideLayout.Html => slide.Page,
            _ => null,
        };
        if (file is null)
        {
            report(BddDiagnosticSeverity.Error, BuildCode, $"Build brings in the parts of a Diagram's picture, an SVG on an Image or Split slide, or an Html slide's page: '{slide.Title}' is a {slide.Layout} slide{(slide.Layout is BddSlideLayout.Image or BddSlideLayout.Split ? " whose picture is no SVG" : string.Empty)}.", slide.BuildLine);
            return;
        }

        var path = Path.GetFullPath(Path.Combine(baseFolder, file));
        var text = File.Exists(path) ? File.ReadAllText(path) : null;
        bool Named(string id) => BddSlideMermaid.IsSource(file)
            ? BddSlideMermaid.Names(text ?? string.Empty, id)
            : text?.Contains($"id=\"{id}\"", StringComparison.Ordinal) == true || text?.Contains($"id='{id}'", StringComparison.Ordinal) == true;

        var moved = new HashSet<string>(StringComparer.Ordinal);
        foreach (var item in slide.Build)
        {
            if (text is not null && !Named(item.Id))
            {
                report(BddDiagnosticSeverity.Error, BuildCode, $"'{file}' has no part with the id '{item.Id}' to build.", slide.BuildLine);
            }

            if (item is { Verb: BddBuildVerb.To, Target: { } target })
            {
                moved.Add(item.Id);
                if (text is not null && !Named(target))
                {
                    report(BddDiagnosticSeverity.Error, BuildCode, $"'{file}' has no part with the id '{target}' for '{item.Id}' to move onto.", slide.BuildLine);
                }
            }
            else if (item.Verb == BddBuildVerb.Back && !moved.Contains(item.Id))
            {
                report(BddDiagnosticSeverity.Error, BuildCode, $"'{item.Id}' moves back before it has moved: write '{item.Id} to <part>' before '{item.Id} back'.", slide.BuildLine);
            }
        }
    }

    /// <summary>Warns of each part to build whose words the slide's line does not say: it comes in between its neighbours.</summary>
    /// <param name="slide">The slide.</param>
    /// <param name="line">Its spoken line; null for none.</param>
    /// <param name="report">Takes a problem.</param>
    internal static void CheckCues(BddVideoSlide slide, string? line, Action<BddDiagnosticSeverity, string, string, int> report)
    {
        ArgumentNullException.ThrowIfNull(slide);
        ArgumentNullException.ThrowIfNull(report);
        if (slide.Build.Count == 0 || line is null)
        {
            return;
        }

        // In the order of the Build: a part may be named more than once.
        foreach (var (cue, item) in BddSlideCues.Times(slide.Build, line, TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(12)).Zip(slide.Build).Where(pair => !pair.First.Found))
        {
            report(BddDiagnosticSeverity.Warning, BuildCode, $"The line of '{slide.Title}' does not say \"{item.Cue}\", so what '{item.Id}' does falls between the parts around it.", slide.BuildLine);
        }
    }

    // The files a slide shows; a File slide with a second file has the letters the pair shares.
    private static void CheckFiles(BddVideoSlide slide, string baseFolder, Action<BddDiagnosticSeverity, string, string, int> report)
    {
        var pair = slide is { Layout: BddSlideLayout.File, RightSide: { } side } ? BddSlideContent.Pair(BddSlideContent.Of(slide, baseFolder), BddSlideContent.Of(side, baseFolder)) : default((bool, double Left, double Right)?);
        CheckSource(slide, baseFolder, report, pair?.Left);
        CheckRight(slide, baseFolder, report, pair?.Right);
    }

    private static void CheckRight(BddVideoSlide slide, string baseFolder, Action<BddDiagnosticSeverity, string, string, int> report, double? letters)
    {
        if (slide.RightSide is not { } right)
        {
            return;
        }

        if (slide.Layout != BddSlideLayout.File)
        {
            report(BddDiagnosticSeverity.Error, MissingPartCode, $"The slide '{slide.Title}' has a Right file, and only a File slide shows one beside its Source.", slide.RightLine);
            return;
        }

        CheckSource(right, baseFolder, report, letters);
    }

    private static void CheckSource(BddVideoSlide slide, string baseFolder, Action<BddDiagnosticSeverity, string, string, int> report, double? letters = null)
    {
        // A Source is a file of the repository: it is there when the script is checked. An Output and a number's
        // file are written by the run, so they are not.
        var source = slide.Source is { } named ? BddSlideData.Resolve(named, baseFolder) : null;
        if (slide.Source is not null && source is null)
        {
            report(BddDiagnosticSeverity.Error, NoImageCode, $"No file '{slide.Source}' beside the file ({baseFolder}) or above it.", slide.SourceLine);
        }
        else if (slide.Output is null && slide.Data is null)
        {
            var shown = BddSlideContent.Of(slide, baseFolder);
            if (slide.Source is not null && shown.Problem is { } unread)
            {
                report(BddDiagnosticSeverity.Error, MissingPartCode, unread, slide.SourceLine);
            }
            else if (shown.MarkProblem(slide) is { } unmarked)
            {
                report(BddDiagnosticSeverity.Error, NoMarkCode, unmarked, slide.MarkLine);
            }

            if (shown.LeftOut is { } leftOut)
            {
                report(BddDiagnosticSeverity.Warning, TooMuchCode, leftOut, slide.SourceLine);
            }

            if (shown.Problem is null && shown.Unreadable(slide, letters) is { } unreadable)
            {
                report(BddDiagnosticSeverity.Warning, UnreadableCode, unreadable, slide.SourceLine);
            }
        }
    }
}
