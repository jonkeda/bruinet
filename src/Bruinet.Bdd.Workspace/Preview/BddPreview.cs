using System.Reflection;
using System.Net;

namespace Bruinet.Bdd.Preview;

/// <summary>What the preview knows besides the file's text.</summary>
public sealed record BddPreviewOptions
{
    /// <summary>Why the file is only parsed, not bound, shown at the top; null when binding.</summary>
    public string? ParseOnlyReason { get; init; }

    /// <summary>
    /// The suite's catalogs: with them, each step shows what it binds to, the page it runs on,
    /// and the gate's diagnostic when it binds to nothing. Null to parse only.
    /// </summary>
    public BddCatalogSet? Catalogs { get; init; }

    /// <summary>The file's scenarios' last runs, by scenario name: each step shows its status, a failed one its message and screenshot.</summary>
    public IReadOnlyDictionary<string, BddScenarioRun> Runs { get; init; } = new Dictionary<string, BddScenarioRun>();

    /// <summary>
    /// The URL a screenshot is shown from, for its path; null when it cannot be shown. The IDE maps
    /// a virtual host to the results folder, since a webview does not load <c>file:</c> URLs.
    /// </summary>
    public Func<string, string?> ImageUrl { get; init; } = path => new Uri(path).AbsoluteUri;

    /// <summary>Whether the scenarios can be run from the preview, and why not; null for no Run buttons (a page on its own).</summary>
    public BddPreviewRunState? Run { get; init; }

    /// <summary>Whether a video script, or a scenario, can be recorded on video, and why not; null for no Record buttons.</summary>
    public BddPreviewRunState? Record { get; init; }

    /// <summary>The file's recorded videos, newest first: the preview lists them to watch.</summary>
    public IReadOnlyList<BddPreviewRecording> Recordings { get; init; } = [];
}

/// <summary>A recorded video the preview lists.</summary>
/// <param name="Path">The video file.</param>
/// <param name="Name">Its file name.</param>
/// <param name="Written">When it was made.</param>
public sealed record BddPreviewRecording(string Path, string Name, DateTime Written);

/// <summary>Whether the preview offers Run on its scenarios.</summary>
/// <param name="CanRun">Whether a scenario can be run by its address.</param>
/// <param name="Reason">Why not, shown on the disabled buttons; null when it can.</param>
public sealed record BddPreviewRunState(bool CanRun, string? Reason = null);

/// <summary>A rendered file: the HTML, and every diagnostic it shows.</summary>
/// <param name="Html">An <c>&lt;article&gt;</c>, every block with its <c>data-line</c>.</param>
/// <param name="Diagnostics">The parse (and, when bound, bind) diagnostics, in line order.</param>
public sealed record BddPreviewResult(string Html, IReadOnlyList<BddDiagnostic> Diagnostics);

/// <summary>
/// Renders a feature or step file as the preview shows it (P1, P3): the engine's parse of the file,
/// so the preview shows what the gate sees. Markdown around the scenarios goes through Markdig, with
/// raw HTML off; each block carries <c>data-line</c>, the file's 1-based line, for scroll sync.
/// </summary>
public static class BddPreview
{
    /// <summary>Renders <paramref name="text"/>, the content of <paramref name="filePath"/>.</summary>
    /// <param name="text">The file's text, which may be unsaved.</param>
    /// <param name="filePath">The file's path, which says whether it is a feature or a step file.</param>
    /// <param name="options">What else the preview knows.</param>
    public static BddPreviewResult Render(string text, string filePath, BddPreviewOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        return Bruinet.Narrator.BddVideoScript.IsVideoScript(filePath)
            ? new BddVideoScriptPreviewWriter(text, filePath, options ?? new BddPreviewOptions()).Write()
            : new BddPreviewWriter(text, filePath, options ?? new BddPreviewOptions()).Write();
    }

    /// <summary>
    /// The stylesheet: every colour a CSS variable (<c>--uat-*</c>), with light, dark and
    /// high-contrast values; a host overrides the variables to follow its theme.
    /// </summary>
    public static string Stylesheet { get; } = ReadStylesheet();

    /// <summary>A whole page around a rendered file, with the stylesheet inline.</summary>
    /// <param name="result">The rendered file.</param>
    /// <param name="title">The page's title.</param>
    public static string Page(BddPreviewResult result, string title)
    {
        ArgumentNullException.ThrowIfNull(result);
        return $"""
            <!DOCTYPE html>
            <html>
            <head>
            <meta charset="utf-8">
            <meta name="color-scheme" content="light dark">
            <title>{WebUtility.HtmlEncode(title)}</title>
            <style>
            {Stylesheet}
            {Bruinet.Narrator.BddVideoTimelineView.Style}
            </style>
            </head>
            <body>
            {result.Html}
            <script>{Bruinet.Narrator.BddVideoTimelineView.Script}{Bruinet.Narrator.BddVideoTimelineView.HostBridge}</script>
            </body>
            </html>
            """;
    }

    /// <summary>
    /// The page an IDE's webview loads once: the stylesheet, a bar with the suite picker and the bind
    /// state, and the script that takes <c>update</c>, <c>scrollTo</c> and <c>theme</c> messages and
    /// sends <c>reveal</c> and <c>pickSuite</c>. The same page in Visual Studio and VS Code.
    /// </summary>
    public static string HostPage { get; } = $"""
        <!DOCTYPE html>
        <html>
        <head>
        <meta charset="utf-8">
        <meta name="color-scheme" content="light dark">
        <meta http-equiv="Content-Security-Policy" content="default-src 'none'; img-src https: data:; media-src https: data:; style-src 'unsafe-inline'; script-src 'unsafe-inline'">
        <title>Scenario Preview</title>
        <style>
        {ReadResource("preview.css")}
        {Bruinet.Narrator.BddVideoTimelineView.Style}
        </style>
        </head>
        <body>
        <header class="uat-bar"><span id="uat-state" class="uat-state" data-state="parse-only">Parsed only</span><button type="button" id="uat-cancel" class="uat-cancel" hidden>Cancel run</button><button type="button" id="uat-delete-file" class="uat-cancel" hidden title="Delete the results of every scenario of this file, in every run">Delete results</button><select id="uat-suite" class="uat-suite" hidden aria-label="Suite"></select></header>
        <div id="uat-paused" class="uat-paused" role="toolbar" aria-label="Paused" hidden><span id="uat-paused-at" class="uat-paused-at"></span><span id="uat-paused-details" class="uat-paused-details" hidden></span><span class="uat-moves"><button type="button" id="uat-screenshot" data-screenshot title="Screenshot of the app now" hidden>&#128247; Screenshot</button><button type="button" id="uat-debug-here" data-debug-here title="Attach the debugger to the runner: the next step stops in it, and Step into goes into its step definition" hidden>&#128027; Debug from here</button><button type="button" data-move="continue" title="Continue (F5)">&#9654; Continue</button><button type="button" data-move="over" title="Step over (Alt+Shift+F10)">&#10556; Step over</button><button type="button" data-move="into" title="Step into (Alt+Shift+F11)">&#8600; Step into</button><button type="button" data-move="out" title="Step out (Ctrl+Shift+F11)">&#8599; Step out</button><button type="button" data-move="stop" title="Stop (Shift+F5)">&#9632; Stop</button></span></div>
        <main id="uat-root"></main>
        <script>
        {ReadResource("preview-host.js")}
        </script>
        <script>
        {Bruinet.Narrator.BddVideoTimelineView.Script}
        </script>
        </body>
        </html>
        """;

    private static string ReadStylesheet() => ReadResource("preview.css");

    private static string ReadResource(string name)
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Bruinet.Bdd.Preview." + name)
            ?? throw new InvalidOperationException($"The preview's {name} is not embedded.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
