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
        CheckShown(slide, baseFolder, report);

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

    // Pictures one after the other, a scene's last picture, and boxes on the picture: each in its place, each picture there.
    private static void CheckShown(BddVideoSlide slide, string baseFolder, Action<BddDiagnosticSeverity, string, string, int> report)
    {
        var holdsPicture = slide.Layout is BddSlideLayout.Image or BddSlideLayout.Split;
        if (slide.Pictures.Count > 0)
        {
            if (slide.Layout != BddSlideLayout.Image)
            {
                report(BddDiagnosticSeverity.Error, MissingPartCode, $"Pictures follow each other on an Image slide: '{slide.Title}' is a {slide.Layout} slide.", slide.PicturesLine);
            }
            else if (slide.Image is not null || slide.Still is not null)
            {
                report(BddDiagnosticSeverity.Error, MissingPartCode, $"The slide '{slide.Title}' has {(slide.Image is not null ? "an Image" : "a Still")} and Pictures: Pictures stand in place of it, so write the first picture first in Pictures.", slide.PicturesLine);
            }

            foreach (var picture in slide.Pictures.Where(picture => !File.Exists(Path.GetFullPath(Path.Combine(baseFolder, picture.File)))))
            {
                report(BddDiagnosticSeverity.Error, NoImageCode, $"No picture '{picture.File}' beside the file ({baseFolder}).", slide.PicturesLine);
            }
        }

        if (slide.Still is not null && !holdsPicture)
        {
            report(BddDiagnosticSeverity.Error, MissingPartCode, $"Still shows a scene's last picture on an Image or Split slide: '{slide.Title}' is a {slide.Layout} slide.", slide.StillLine);
        }
        else if (slide.Still is not null && slide.Image is not null)
        {
            report(BddDiagnosticSeverity.Error, MissingPartCode, $"The slide '{slide.Title}' has an Image and a Still: a Still stands in place of the Image.", slide.StillLine);
        }

        if (slide.Spots.Count > 0 && !holdsPicture)
        {
            report(BddDiagnosticSeverity.Error, MissingPartCode, $"Spot marks a place on the picture of an Image or Split slide: '{slide.Title}' is a {slide.Layout} slide.", slide.SpotLine);
        }
        else if (slide.Spots.Count > 0 && BddSlidePictures.IsDrawing(slide.Image))
        {
            report(BddDiagnosticSeverity.Error, MissingPartCode, $"Spot marks a place on a picture that is no drawing: the picture of '{slide.Title}' is an SVG, so draw the box in it and bring it in with Build.", slide.SpotLine);
        }
    }

    /// <summary>Reports a <c>Still</c> that names no scene of the script: only a recorded scene has a last picture.</summary>
    /// <param name="script">The script.</param>
    /// <param name="report">Takes a problem.</param>
    internal static void CheckStills(BddVideoScript script, Action<BddDiagnosticSeverity, string, string, int> report)
    {
        // In a draft a card stands where the scene will be.
        var scenes = script.Scenes.Where(scene => scene.Slide is null or { SceneCard: true }).Select(scene => scene.Name).ToList();
        foreach (var slide in script.Scenes.Select(scene => scene.Slide).Where(slide => slide?.Still is not null))
        {
            if (!scenes.Contains(slide!.Still!, StringComparer.OrdinalIgnoreCase))
            {
                report(BddDiagnosticSeverity.Error, NoImageCode, $"Still is the title of a scene of this script, whose last picture the slide shows: no scene is called '{slide.Still}'. {(scenes.Count == 0 ? "The script has no scene." : $"Its scenes: {string.Join(", ", scenes)}.")}", slide.StillLine);
            }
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
            BddSlideLayout.Image when slide.Image is null && slide.Generate is null && slide.Pictures.Count == 0 && slide.Still is null => "an Image, Pictures, a Still, or a picture to Generate",
            BddSlideLayout.Table when !hasTable && slide.Data is null && slide.Source is null => "a table, a Data file or a Source",
            BddSlideLayout.Change when slide.Source is null || slide.Before is null => "a Source and what it was Before",
            BddSlideLayout.File when slide.Source is null => "a Source",
            BddSlideLayout.Terminal when slide.Output is null && slide.Run is null => "an Output or a command to Run",
            BddSlideLayout.Numbers or BddSlideLayout.Chart when !hasTable && slide.Data is null => "a Label | Value table or a Data file",
            BddSlideLayout.Split when slide.Lines.Count == 0 || (slide.Image is null && slide.Generate is null && slide.Still is null) => "bullet lines and an Image, a Still, or a picture to Generate",
            BddSlideLayout.Html when slide.Page is null => "a Page",
            BddSlideLayout.Diagram when slide.Image is null || (!slide.Image.EndsWith(".svg", StringComparison.OrdinalIgnoreCase) && !BddSlideMermaid.IsSource(slide.Image)) => "an Image that is an SVG or a Mermaid source (.mmd)",
            _ => null,
        };
    }
    private static void CheckBuild(BddVideoSlide slide, string baseFolder, Action<BddDiagnosticSeverity, string, string, int> report)
    {
        foreach (var drawing in new[] { slide.Image, slide.After }.Where(BddSlidePictures.IsDrawing))
        {
            CheckHeld(Path.GetFullPath(Path.Combine(baseFolder, drawing!)), slide.ImageLine, report);
        }

        if (slide.Without.Count > 0)
        {
            if (Parts(slide, baseFolder) is var (drawn, _, drawingKnown, has) && slide.Layout != BddSlideLayout.Html && BddSlidePictures.IsDrawing(slide.Image))
            {
                CheckWithout(slide.Without, slide.WithoutLine, slide.Build, drawn, "Build", id => !drawingKnown || has(id), report);
            }
            else
            {
                report(BddDiagnosticSeverity.Error, BuildCode, $"Without leaves parts of a drawing out: the picture of '{slide.Title}' is no SVG.", slide.WithoutLine);
            }
        }

        if (slide.Build.Count == 0)
        {
            return;
        }

        if (Parts(slide, baseFolder) is not var (shown, only, known, named))
        {
            report(BddDiagnosticSeverity.Error, BuildCode, $"Build brings in the parts of a Diagram's picture, an SVG on an Image or Split slide, or an Html slide's page, and names the picture of an Image or Split slide as '{BddVideoSlide.PictureId}': '{slide.Title}' is a {slide.Layout} slide{(slide.Layout is BddSlideLayout.Image or BddSlideLayout.Split ? " with no picture" : string.Empty)}.", slide.BuildLine);
            return;
        }

        CheckParts(slide.Build.Select(item => (item, slide.BuildLine)), shown, only, id => !known || named(id), "build", report);
    }

    // Each part named is one the picture has, a part moves onto one it has, and moves back only after it moved.
    internal static void CheckParts(IEnumerable<(BddBuildItem Item, int Line)> items, string shown, string only, Func<string, bool> named, string what, Action<BddDiagnosticSeverity, string, string, int> report)
    {
        var moved = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (item, line) in items)
        {
            if (!named(item.Id))
            {
                report(BddDiagnosticSeverity.Error, BuildCode, $"{shown} has no part with the id '{item.Id}' to {what}{only}.", line);
            }

            if (item is { Verb: BddBuildVerb.To, Target: { } target })
            {
                moved.Add(item.Id);
                if (!named(target))
                {
                    report(BddDiagnosticSeverity.Error, BuildCode, $"{shown} has no part with the id '{target}' for '{item.Id}' to move onto{only}.", line);
                }
            }
            else if (item.Verb == BddBuildVerb.Back && !moved.Contains(item.Id))
            {
                report(BddDiagnosticSeverity.Error, BuildCode, $"'{item.Id}' moves back before it has moved: write '{item.Id} to <part>' before '{item.Id} back'.", line);
            }
        }
    }

    // Each part left out is one the drawing has, and none is also told to do something: the two say opposite things.
    internal static void CheckWithout(IReadOnlyList<string> without, int line, IEnumerable<BddBuildItem> acted, string shown, string field, Func<string, bool> named, Action<BddDiagnosticSeverity, string, string, int> report)
    {
        var told = acted.Select(item => item.Id).ToHashSet(StringComparer.Ordinal);
        foreach (var id in without)
        {
            if (!named(id))
            {
                report(BddDiagnosticSeverity.Error, BuildCode, $"{shown} has no part with the id '{id}' to leave out.", line);
            }
            else if (told.Contains(id))
            {
                report(BddDiagnosticSeverity.Error, BuildCode, $"'{id}' is left out by Without and named in {field}: a part left out is not seen in this part of the video, so take it out of one of the two.", line);
            }
        }
    }

    // Each picture a drawing holds (<image href>) is a file beside the drawing.
    internal static void CheckHeld(string drawing, int line, Action<BddDiagnosticSeverity, string, string, int> report)
    {
        foreach (var (written, path) in BddDrawing.Pictures(drawing).Where(held => !File.Exists(held.Path)))
        {
            report(BddDiagnosticSeverity.Error, NoImageCode, $"No picture '{written}' beside the drawing '{Path.GetFileName(drawing)}' that holds it ({Path.GetDirectoryName(path)}).", line);
        }
    }

    internal static bool HasId(string? text, string id)
        => text?.Contains($"id=\"{id}\"", StringComparison.Ordinal) == true || text?.Contains($"id='{id}'", StringComparison.Ordinal) == true;

    // What a Build may name on the slide: how the picture or page is called in a message, what to add when it has one
    // part only, whether its parts are known (a file that is not there names none), and whether an id is one of them.
    // Null for a slide with nothing to build.
    private static (string Shown, string Only, bool Known, Func<string, bool> Named)? Parts(BddVideoSlide slide, string baseFolder)
    {
        var holdsPicture = slide.Layout is BddSlideLayout.Image or BddSlideLayout.Split;
        var file = slide.Layout switch
        {
            BddSlideLayout.Diagram => slide.Image,
            BddSlideLayout.Image or BddSlideLayout.Split when BddSlidePictures.IsDrawing(slide.Image) => slide.Image,
            BddSlideLayout.Html => slide.Page,
            _ => null,
        };
        if (file is null)
        {
            // A picture that is no drawing has one part: itself.
            return holdsPicture && (slide.Image is not null || slide.Generate is not null || slide.Still is not null || slide.Pictures.Count > 0)
                ? ($"The picture of '{slide.Title}'", $": it is no drawing, so its one part is '{BddVideoSlide.PictureId}', the picture itself", true, id => id == BddVideoSlide.PictureId)
                : null;
        }

        var path = Path.GetFullPath(Path.Combine(baseFolder, file));
        var text = File.Exists(path) ? File.ReadAllText(path) : null;
        return ($"'{file}'", string.Empty, text is not null, id => BddSlideMermaid.IsSource(file)
            ? BddSlideMermaid.Names(text ?? string.Empty, id)
            : HasId(text, id));
    }

    /// <summary>Warns of each part to build whose words the slide's line does not say: it comes in between its neighbours.</summary>
    /// <param name="slide">The slide.</param>
    /// <param name="line">Its spoken line; null for none.</param>
    /// <param name="report">Takes a problem.</param>
    internal static void CheckCues(BddVideoSlide slide, string? line, Action<BddDiagnosticSeverity, string, string, int> report)
    {
        ArgumentNullException.ThrowIfNull(slide);
        ArgumentNullException.ThrowIfNull(report);
        if (line is null)
        {
            return;
        }

        // In the order of the Build: a part may be named more than once.
        foreach (var (cue, item) in Unsaid(slide.Build))
        {
            report(BddDiagnosticSeverity.Warning, BuildCode, $"The line of '{slide.Title}' does not say \"{item.Cue}\", so what '{item.Id}' does falls between the parts around it.", slide.BuildLine);
        }

        foreach (var (cue, item) in Unsaid(slide.PictureCued))
        {
            report(BddDiagnosticSeverity.Warning, BuildCode, $"The line of '{slide.Title}' does not say \"{item.Cue}\", so the picture it brings comes between the pictures around it.", slide.PicturesLine);
        }

        foreach (var (cue, item) in Unsaid(slide.SpotCued))
        {
            report(BddDiagnosticSeverity.Warning, BuildCode, $"The line of '{slide.Title}' does not say \"{item.Cue}\", so the Spot it brings comes in between the ones around it.", slide.SpotLine);
        }

        IEnumerable<(BddCue Cue, BddBuildItem Item)> Unsaid(IReadOnlyList<BddBuildItem> items)
            => items.Count == 0 ? [] : BddSlideCues.Times(items, line, TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(12)).Zip(items).Where(pair => !pair.First.Found);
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
