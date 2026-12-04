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

        var hasTable = slide.Rows.Count > 0;
        switch (slide.Layout)
        {
            case BddSlideLayout.Text when slide.Lines.Count == 0:
                Missing("bullet lines (- …)");
                break;
            case BddSlideLayout.Image when slide.Image is null:
                Missing("an Image");
                break;
            case BddSlideLayout.Table when !hasTable && slide.Data is null && slide.Source is null:
                Missing("a table, a Data file or a Source");
                break;
            case BddSlideLayout.File when slide.Source is null:
                Missing("a Source");
                break;
            case BddSlideLayout.Terminal when slide.Output is null:
                Missing("an Output");
                break;
            case BddSlideLayout.Numbers when !hasTable && slide.Data is null:
                Missing("a Label | Value table or a Data file");
                break;
            case BddSlideLayout.Split when slide.Lines.Count == 0 || slide.Image is null:
                Missing("bullet lines and an Image");
                break;
            case BddSlideLayout.Html when slide.Page is null:
                Missing("a Page");
                break;
        }

        if (slide.Page is { } page && !File.Exists(Path.GetFullPath(Path.Combine(baseFolder, page))))
        {
            report(BddDiagnosticSeverity.Error, NoImageCode, $"No page '{page}' beside the file ({baseFolder}).", slide.LayoutLine);
        }

        CheckSource(slide, baseFolder, report);

        if (slide.Image is { } image && !File.Exists(Path.GetFullPath(Path.Combine(baseFolder, image))))
        {
            report(BddDiagnosticSeverity.Error, NoImageCode, $"No picture '{image}' beside the file ({baseFolder}).", slide.ImageLine);
        }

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

    private static void CheckSource(BddVideoSlide slide, string baseFolder, Action<BddDiagnosticSeverity, string, string, int> report)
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
        }
    }
}
