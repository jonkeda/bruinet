using Bruinet.Html.Playwright;
using Bruinet.Narrator;
using Xunit;

namespace Bruinet.Recording.Tests;

/// <summary>
/// A Table slide taller than the slide is drawn smaller until it fits, not below the letters a phone reads; what still
/// does not fit is said by the renderer, on a still slide and on a moving one alike.
/// </summary>
public sealed class PlaywrightTableFitTests : IDisposable
{
    private const string Long = "a cell long enough to wrap onto a second line in its column";

    private readonly string _folder = Directory.CreateTempSubdirectory("bruinet-table-fit-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [ChromiumFact]
    public async Task Six_rows_whose_cells_wrap_are_drawn_smaller_until_all_are_seen()
    {
        var leftOut = await new PlaywrightSlideRenderer().RenderLeftOutAsync(Page(rows: 6), Path.Combine(_folder, "slide.png"), 1920, 1080);

        Assert.Null(leftOut);
    }

    [ChromiumFact]
    public async Task A_table_too_tall_even_at_the_smallest_letters_says_how_many_rows_are_seen()
    {
        var leftOut = await new PlaywrightSlideRenderer().RenderLeftOutAsync(Page(rows: 10, cell: $"{Long}, {Long}, {Long}"), Path.Combine(_folder, "slide.png"), 1920, 1080);

        Assert.NotNull(leftOut);
        Assert.Contains("of its 10 rows are seen", leftOut, StringComparison.Ordinal);
        Assert.Contains("22 pixels", leftOut, StringComparison.Ordinal);
    }

    [ChromiumFact]
    public async Task A_moving_slide_says_it_too()
    {
        var frames = Path.Combine(_folder, "frames");

        var leftOut = await new PlaywrightFrameRenderer().RenderLeftOutAsync(new FrameRequest(Page(rows: 10, cell: $"{Long}, {Long}, {Long}"), frames, 1920, 1080, 10, TimeSpan.Zero));

        Assert.Contains("of its 10 rows are seen", leftOut, StringComparison.Ordinal);
    }

    // A Table slide of four columns, its rows' cells as long as asked, written as the video composer writes it.
    private string Page(int rows, string cell = Long)
    {
        var table = "| Id | Subtask | Tier | Why there |\n| --- | --- | --- | --- |\n"
            + string.Concat(Enumerable.Range(1, rows).Select(row => $"| TOD.02.{row} | {cell} | U | {cell} |\n"));
        var text = $"# Video: V\n\n## Slide: S\n\n| Field | Value |\n| --- | --- |\n| Layout | Table |\n\n{table}";
        var check = BddVideoScriptCheck.Check(text, Path.Combine(_folder, "v.video.md"));
        var path = Path.Combine(_folder, "slide.html");
        File.WriteAllText(path, BddSlideScenes.Page(check.Script!.Scenes[0].Slide!, _folder));
        return path;
    }
}
