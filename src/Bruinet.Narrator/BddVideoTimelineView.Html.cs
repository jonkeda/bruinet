using System.Globalization;
using System.Net;
using System.Text;

namespace Bruinet.Narrator;

/// <summary>How the timeline component is written into a page.</summary>
public sealed record BddTimelineHtmlOptions
{
    /// <summary>The made video's URL, for a video above the timeline; null for none (or <see cref="VideoElement"/>).</summary>
    public string? VideoUrl { get; init; }

    /// <summary>The id of a video already on the page that the timeline drives; null to write its own.</summary>
    public string? VideoElement { get; init; }

    /// <summary>The URL a file (a part's picture) is shown from; null when it cannot be shown.</summary>
    public Func<string, string?> FileUrl { get; init; } = path => new Uri(path).AbsoluteUri;

    /// <summary>Whether the clicked block's line also gets a <c>vscode://</c> link, for a page in a plain browser.</summary>
    public bool EditorLinks { get; init; }

    /// <summary>Whether the page offers to write a note at the moment the video is at (E5).</summary>
    public bool Notes { get; init; }

    /// <summary>Where a note is posted (<c>{at, note}</c> as JSON); null to offer the note as a row to copy.</summary>
    public string? NoteEndpoint { get; init; }
}

public static partial class BddVideoTimelineView
{
    private static readonly (BddTimelineLane Lane, string Name)[] Lanes =
    [
        (BddTimelineLane.Line, "Lines"),
        (BddTimelineLane.Step, "Steps"),
        (BddTimelineLane.Touch, "Actions"),
        (BddTimelineLane.Zoom, "Zoom"),
        (BddTimelineLane.Overlay, "Overlays"),
        (BddTimelineLane.Speed, "Speed"),
        (BddTimelineLane.Note, "Notes"),
    ];

    /// <summary>The component: the video (or the parts' pictures), and the lanes on one time axis. Needs <see cref="Style"/> and <see cref="Script"/> on the page.</summary>
    /// <param name="view">The timeline.</param>
    /// <param name="id">The component's element id, unique on the page.</param>
    /// <param name="options">The video, the files' URLs, the links and the notes.</param>
    public static string Html(BddTimelineView view, string id, BddTimelineHtmlOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(view);
        ArgumentNullException.ThrowIfNull(id);
        options ??= new BddTimelineHtmlOptions();
        var duration = Math.Max(view.Duration, 0.1);
        var html = new StringBuilder();
        var video = options.VideoElement ?? (options.VideoUrl is null ? null : id + "-video");
        html.Append(CultureInfo.InvariantCulture, $"<section class=\"bvt\" id=\"{Encode(id)}\" data-duration=\"{N(duration)}\"");
        if (video is not null)
        {
            html.Append(CultureInfo.InvariantCulture, $" data-video=\"{Encode(video)}\"");
        }

        if (view.Script is { } script)
        {
            html.Append(CultureInfo.InvariantCulture, $" data-file=\"{Encode(script)}\"");
        }

        if (options.EditorLinks)
        {
            html.Append(" data-links");
        }

        html.Append(">\n");
        Head(html, view);
        if (options.VideoElement is null)
        {
            Screen(html, view, options, video);
        }

        html.Append("<div class=\"bvt-lanes\">\n");
        Axis(html, duration);
        PartLane(html, view, options, duration);
        foreach (var (lane, name) in Lanes)
        {
            var items = view.Items.Where(item => item.Lane == lane).ToList();
            if (items.Count > 0 || (lane == BddTimelineLane.Note && options.Notes))
            {
                Lane(html, lane, name, items, duration);
            }
        }

        html.Append("<div class=\"bvt-playhead\" aria-hidden=\"true\"></div>\n</div>\n");
        html.Append("<p class=\"bvt-info\" aria-live=\"polite\">Click a block to play the video from there and open its line.</p>\n");
        if (options.Notes)
        {
            NoteForm(html, options.NoteEndpoint);
        }

        html.Append("</section>\n");
        return html.ToString();
    }

    /// <summary>A page of its own: the title, the component with its video, notes when asked, its style and script, and the hosts' bridge.</summary>
    /// <param name="view">The timeline.</param>
    /// <param name="options">The video, the files' URLs, the links and the notes.</param>
    public static string Page(BddTimelineView view, BddTimelineHtmlOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(view);
        return $"""
            <!DOCTYPE html>
            <html lang="en">
            <head>
            <meta charset="utf-8">
            <meta name="viewport" content="width=device-width, initial-scale=1">
            <meta name="color-scheme" content="light dark">
            <title>{Encode(view.Title)}</title>
            <style>
            body {"{"} margin: 0; font: 14px/1.45 system-ui, -apple-system, "Segoe UI", sans-serif; background: Canvas; color: CanvasText; {"}"}
            main {"{"} max-width: 1200px; margin: 0 auto; padding: 16px; {"}"}
            h1 {"{"} font-size: 1.3em; margin: 0 0 8px; {"}"}
            {Style}
            </style>
            </head>
            <body>
            <main>
            <h1>{Encode(view.Title)}</h1>
            {Html(view, "timeline", options)}
            </main>
            <script>{Script}</script>
            <script>{HostBridge}</script>
            </body>
            </html>
            """;
    }

    // The video, and the part's picture where there is no video, or no video a host can play.
    private static void Screen(StringBuilder html, BddTimelineView view, BddTimelineHtmlOptions options, string? video)
    {
        var first = view.Parts.Select(part => part.Picture is null ? null : options.FileUrl(part.Picture)).FirstOrDefault(url => url is not null);
        html.Append("<div class=\"bvt-screen\">");
        if (options.VideoUrl is { } url)
        {
            html.Append(CultureInfo.InvariantCulture, $"<video id=\"{Encode(video!)}\" controls preload=\"metadata\" src=\"{Encode(url)}\"></video>");
        }

        html.Append(CultureInfo.InvariantCulture, $"<img class=\"bvt-still\" alt=\"The part's picture\"{(first is null ? " hidden" : $" src=\"{Encode(first)}\"")}{(options.VideoUrl is null ? string.Empty : " hidden")}>");
        html.Append("</div>\n");
    }

    private static void PartLane(StringBuilder html, BddTimelineView view, BddTimelineHtmlOptions options, double duration)
    {
        html.Append("<div class=\"bvt-lane\" data-lane=\"part\"><span class=\"bvt-label\">Parts</span><div class=\"bvt-track\">");
        foreach (var part in view.Parts)
        {
            var picture = part.Picture is null ? null : options.FileUrl(part.Picture);
            var title = $"{part.Number}. {(part.IsSlide ? "Slide" : "Scene")}: {part.Name} ({Time(part.Start)}-{Time(part.End)}){(part.Stale ? " - changed in the script since the video was made" : string.Empty)}";
            html.Append(CultureInfo.InvariantCulture, $"<button type=\"button\" class=\"bvt-block bvt-part{(part.Stale ? " bvt-stale" : string.Empty)}\" data-kind=\"{(part.IsSlide ? "slide" : "scene")}\" style=\"left:{P(part.Start, duration)}%;width:{P(part.End - part.Start, duration)}%\" data-at=\"{N(part.Start)}\" data-end=\"{N(part.End)}\"{LineAttribute(part.Line, null)}{(picture is null ? string.Empty : $" data-picture=\"{Encode(picture)}\"")} title=\"{Encode(title)}\"><span>{part.Number} {Encode(part.Name)}</span></button>");
        }

        html.Append("</div></div>\n");
    }

    private static void Lane(StringBuilder html, BddTimelineLane lane, string name, List<BddTimelineItem> items, double duration)
    {
        html.Append(CultureInfo.InvariantCulture, $"<div class=\"bvt-lane\" data-lane=\"{lane.ToString().ToLowerInvariant()}\"><span class=\"bvt-label\">{name}</span><div class=\"bvt-track\">");
        foreach (var item in items)
        {
            var title = $"{Time(item.Start)} {name.TrimEnd('s')}: {item.Text}{(item.Line is { } line ? $" (line {line})" : string.Empty)}{(item.Stale ? " - changed in the script since the video was made" : string.Empty)}";
            html.Append(CultureInfo.InvariantCulture, $"<button type=\"button\" class=\"bvt-block{(item.Stale ? " bvt-stale" : string.Empty)}\" style=\"left:{P(Math.Min(item.Start, duration), duration)}%;width:{P(Math.Max(item.End - item.Start, 0), duration)}%\" data-at=\"{N(item.Start)}\" data-end=\"{N(item.End)}\"{LineAttribute(item.Line, item.File)} title=\"{Encode(title)}\"><span>{Encode(item.Text)}</span></button>");
        }

        html.Append("</div></div>\n");
    }

    // A note at the moment the video is at: posted to the page's endpoint, or offered as a row to copy.
    private static void NoteForm(StringBuilder html, string? endpoint)
    {
        html.Append(CultureInfo.InvariantCulture, $"<form class=\"bvt-note\"{(endpoint is null ? string.Empty : $" data-endpoint=\"{Encode(endpoint)}\"")}><label>Note at <output class=\"bvt-note-at\">0:00</output> <input name=\"note\" autocomplete=\"off\" placeholder=\"What to change here\" required></label> ");
        html.Append(endpoint is null ? "<button type=\"submit\">Copy as a row</button>" : "<button type=\"submit\">Add note</button>");
        html.Append(" <span class=\"bvt-note-said\" aria-live=\"polite\"></span></form>\n");
    }

    private static void Head(StringBuilder html, BddTimelineView view)
    {
        var stale = view.Parts.Count(part => part.Stale) + view.Items.Count(item => item.Stale);
        html.Append("<p class=\"bvt-head\">");
        html.Append(CultureInfo.InvariantCulture, $"<span>{view.Parts.Count} parts, {Time(view.Duration)}{(view.Estimated ? "+" : string.Empty)}</span>");
        if (view.Estimated)
        {
            html.Append(" <span class=\"bvt-tag\">estimated: nothing is made yet, the times are the check's</span>");
        }

        if (stale > 0)
        {
            html.Append(CultureInfo.InvariantCulture, $" <span class=\"bvt-tag bvt-stale\">{stale} out of date: changed in the script since the video was made</span>");
        }
        else if (view.ScriptChanged)
        {
            html.Append(" <span class=\"bvt-tag\">the script was saved after the video was made</span>");
        }

        html.Append("</p>\n");
    }

    private static void Axis(StringBuilder html, double duration)
    {
        var step = duration switch { <= 20 => 2, <= 60 => 5, <= 180 => 15, <= 600 => 30, _ => 60 };
        html.Append("<div class=\"bvt-lane bvt-axis\" aria-hidden=\"true\"><span class=\"bvt-label\"></span><div class=\"bvt-track\">");
        for (var at = 0; at <= duration; at += step)
        {
            html.Append(CultureInfo.InvariantCulture, $"<span class=\"bvt-tick\" style=\"left:{P(at, duration)}%\">{Time(at)}</span>");
        }

        html.Append("</div></div>\n");
    }

    private static string LineAttribute(int? line, string? file)
        => line is { } at ? string.Create(CultureInfo.InvariantCulture, $" data-at-line=\"{at}\"{(file is null ? string.Empty : $" data-file=\"{Encode(file)}\"")}") : string.Empty;

    private static string Time(double seconds)
    {
        var whole = (int)Math.Floor(Math.Max(0, seconds));
        return string.Create(CultureInfo.InvariantCulture, $"{whole / 60}:{whole % 60:00}");
    }

    private static string P(double value, double of) => Math.Round(value / of * 100, 3).ToString("0.###", CultureInfo.InvariantCulture);

    private static string N(double value) => Math.Round(value, 3).ToString("0.###", CultureInfo.InvariantCulture);

    private static string Encode(string value) => WebUtility.HtmlEncode(value);

    /// <summary>The component's style: its own variables, falling back to the preview's (<c>--uat-*</c>) and then the system's colours.</summary>
    public static string Style { get; } = """
        .bvt { --bvt-fg: var(--uat-fg, CanvasText); --bvt-muted: var(--uat-muted, GrayText); --bvt-border: var(--uat-border, #8888); --bvt-surface: var(--uat-surface, #8881); --bvt-accent: var(--uat-accent, #0969da); --bvt-stale: #d4a72c;
          margin: 12px 0; color: var(--bvt-fg); font-size: 12px; }
        .bvt-head { margin: 0 0 6px; color: var(--bvt-muted); }
        .bvt-tag { border: 1px solid var(--bvt-border); border-radius: 8px; padding: 0 6px; margin-left: 4px; }
        .bvt-tag.bvt-stale { border-color: var(--bvt-stale); color: var(--bvt-fg); }
        .bvt-screen { background: #000; border-radius: 6px; overflow: hidden; margin-bottom: 6px; text-align: center; }
        .bvt-screen video, .bvt-screen img { display: block; width: 100%; max-height: 60vh; object-fit: contain; margin: 0 auto; }
        .bvt-screen img[hidden], .bvt-screen video[hidden] { display: none; }
        .bvt-lanes { position: relative; border: 1px solid var(--bvt-border); border-radius: 6px; background: var(--bvt-surface); padding: 2px 0; user-select: none; }
        .bvt-lane { display: flex; align-items: stretch; min-height: 22px; }
        .bvt-label { flex: 0 0 64px; padding: 3px 6px; color: var(--bvt-muted); font-size: 11px; white-space: nowrap; }
        .bvt-track { position: relative; flex: 1 1 auto; margin-right: 8px; cursor: pointer; }
        .bvt-axis { min-height: 16px; }
        .bvt-tick { position: absolute; top: 0; font-size: 10px; color: var(--bvt-muted); border-left: 1px solid var(--bvt-border); padding-left: 2px; }
        .bvt-block { position: absolute; top: 2px; bottom: 2px; min-width: 3px; box-sizing: border-box; margin: 0; padding: 0 3px; overflow: hidden; white-space: nowrap; text-overflow: ellipsis;
          font: inherit; font-size: 11px; text-align: left; color: var(--bvt-fg); border: 1px solid var(--bvt-border); border-radius: 3px; background: color-mix(in srgb, var(--bvt-lane, #888) 28%, transparent); cursor: pointer; }
        .bvt-block > span { pointer-events: none; }
        .bvt-block:hover, .bvt-block:focus-visible { outline: 2px solid var(--bvt-accent); z-index: 2; }
        .bvt-block[data-selected] { outline: 2px solid var(--bvt-accent); z-index: 3; }
        .bvt-block.bvt-stale { border: 1px dashed var(--bvt-stale); background-image: repeating-linear-gradient(135deg, transparent 0 5px, color-mix(in srgb, var(--bvt-stale) 35%, transparent) 5px 8px); }
        .bvt-part { font-weight: 600; }
        .bvt-part[data-current] { box-shadow: inset 0 -3px 0 var(--bvt-accent); }
        .bvt-part[data-kind="slide"] { --bvt-lane: #8957e5; }
        .bvt-part[data-kind="scene"] { --bvt-lane: #1f883d; }
        .bvt-lane[data-lane="line"] { --bvt-lane: #0969da; }
        .bvt-lane[data-lane="step"] { --bvt-lane: #1a7f37; }
        .bvt-lane[data-lane="touch"] { --bvt-lane: #cf222e; }
        .bvt-lane[data-lane="zoom"] { --bvt-lane: #bf8700; }
        .bvt-lane[data-lane="overlay"] { --bvt-lane: #6e7781; }
        .bvt-lane[data-lane="speed"] { --bvt-lane: #e16f24; }
        .bvt-lane[data-lane="note"] { --bvt-lane: #d4a72c; }
        .bvt-playhead { position: absolute; top: 0; bottom: 0; width: 2px; background: var(--bvt-accent); pointer-events: none; left: 72px; }
        .bvt-info { margin: 6px 0 0; min-height: 1.4em; color: var(--bvt-muted); }
        .bvt-info a { color: var(--bvt-accent); margin-left: 6px; }
        .bvt-note { display: flex; gap: 6px; align-items: center; margin-top: 6px; flex-wrap: wrap; }
        .bvt-note label { display: flex; gap: 6px; align-items: center; flex: 1 1 320px; }
        .bvt-note input { flex: 1 1 auto; font: inherit; padding: 3px 6px; }
        .bvt-note-said { color: var(--bvt-muted); }
        """;

    /// <summary>
    /// The component's behaviour, once per page, for every component on it however it got there (a page update that
    /// replaces the HTML included): a block or a moment of the track seeks the video and raises
    /// <see cref="OpenEvent"/>; a moment the person seeks to in the video raises it for the line said then; a note is
    /// posted, or copied as a row.
    /// </summary>
    public static string Script { get; } = """
        (function () {
          "use strict";
          if (window.__bruinetTimeline) { return; }
          window.__bruinetTimeline = true;
          const ours = new WeakSet();
          function videoOf(root) { const id = root.getAttribute("data-video"); return id ? document.getElementById(id) : null; }
          function duration(root) { return Number(root.getAttribute("data-duration")) || 1; }
          function time(seconds) { const whole = Math.max(0, Math.floor(seconds)); return Math.floor(whole / 60) + ":" + String(whole % 60).padStart(2, "0"); }
          function now(root) { const video = videoOf(root); return video && !root.hasAttribute("data-novideo") ? video.currentTime : Number(root.getAttribute("data-t") || 0); }
          function blocks(root, lane) { return Array.from(root.querySelectorAll('.bvt-lane[data-lane="' + lane + '"] .bvt-block')); }
          function at(block) { return Number(block.getAttribute("data-at")); }
          function end(block) { return Number(block.getAttribute("data-end")); }
          function blockAt(root, lane, t) { return blocks(root, lane).filter((block) => at(block) <= t + 0.01 && t < end(block)).pop() || null; }
          // The script line behind a moment: the line said then, else the step, else the part.
          function behind(root, t) { return blockAt(root, "line", t) || blockAt(root, "step", t) || blockAt(root, "part", t); }
          function open(root, block) {
            const line = Number(block && block.getAttribute("data-at-line"));
            if (!line) { return; }
            const file = block.getAttribute("data-file") || root.getAttribute("data-file");
            root.dispatchEvent(new CustomEvent("bruinet-open", { bubbles: true, detail: { file: file, line: line } }));
          }
          function say(root, block) {
            const info = root.querySelector(".bvt-info");
            if (!info || !block) { return; }
            const line = block.getAttribute("data-at-line");
            const file = block.getAttribute("data-file") || root.getAttribute("data-file") || "";
            info.textContent = time(at(block)) + "  " + block.title;
            if (line && file && root.hasAttribute("data-links")) {
              const link = document.createElement("a");
              link.href = "vscode://file/" + file.replace(/\\/g, "/") + ":" + line;
              link.textContent = "Open in VS Code";
              info.appendChild(link);
            }
          }
          function select(root, block) {
            for (const selected of root.querySelectorAll("[data-selected]")) { selected.removeAttribute("data-selected"); }
            if (block) { block.setAttribute("data-selected", ""); }
          }
          function show(root, t) {
            const lanes = root.querySelector(".bvt-lanes");
            const track = root.querySelector(".bvt-lane .bvt-track");
            const head = root.querySelector(".bvt-playhead");
            if (lanes && track && head) {
              const left = track.getBoundingClientRect().left - lanes.getBoundingClientRect().left;
              head.style.left = (left + track.clientWidth * Math.min(1, t / duration(root))) + "px";
            }
            const part = blockAt(root, "part", t) || blocks(root, "part").pop();
            for (const current of root.querySelectorAll(".bvt-part[data-current]")) { if (current !== part) { current.removeAttribute("data-current"); } }
            if (part) { part.setAttribute("data-current", ""); }
            const still = root.querySelector(".bvt-still");
            const video = videoOf(root);
            if (still && part && part.getAttribute("data-picture") && (!video || root.hasAttribute("data-novideo"))) {
              still.src = part.getAttribute("data-picture");
              still.hidden = false;
            }
            const output = root.querySelector(".bvt-note-at");
            if (output) { output.textContent = time(t); }
          }
          function seek(root, t) {
            root.setAttribute("data-t", String(t));
            const video = videoOf(root);
            if (video && !root.hasAttribute("data-novideo")) {
              ours.add(video);
              video.currentTime = t;
            }
            show(root, t);
          }
          function rootsOf(video) { return Array.from(document.querySelectorAll(".bvt")).filter((root) => videoOf(root) === video); }
          document.addEventListener("click", (event) => {
            const root = event.target.closest && event.target.closest(".bvt");
            if (!root) { return; }
            const block = event.target.closest(".bvt-block");
            if (block) {
              event.preventDefault();
              seek(root, at(block));
              select(root, block);
              say(root, block);
              open(root, block);
              return;
            }
            const track = event.target.closest(".bvt-track");
            if (track && !event.target.closest(".bvt-axis")) {
              const box = track.getBoundingClientRect();
              const t = Math.max(0, Math.min(1, (event.clientX - box.left) / box.width)) * duration(root);
              seek(root, t);
              const found = behind(root, t);
              select(root, found);
              say(root, found);
              open(root, found);
            }
          });
          document.addEventListener("timeupdate", (event) => {
            for (const root of rootsOf(event.target)) { root.setAttribute("data-t", String(event.target.currentTime)); show(root, event.target.currentTime); }
          }, true);
          // A moment the person sought in the video: the line said then is opened.
          document.addEventListener("seeked", (event) => {
            if (ours.has(event.target)) { ours.delete(event.target); return; }
            for (const root of rootsOf(event.target)) {
              const found = behind(root, event.target.currentTime);
              select(root, found);
              say(root, found);
              open(root, found);
            }
          }, true);
          // A video the host cannot play (VS Code's webview has no H.264): the parts' pictures stand in.
          document.addEventListener("error", (event) => {
            if (!(event.target instanceof HTMLVideoElement)) { return; }
            for (const root of rootsOf(event.target)) {
              root.setAttribute("data-novideo", "");
              event.target.hidden = true;
              show(root, now(root));
            }
          }, true);
          document.addEventListener("focusin", (event) => {
            const form = event.target.closest && event.target.closest(".bvt-note");
            const video = form && videoOf(form.closest(".bvt"));
            if (video && !video.paused) { video.pause(); }
          });
          document.addEventListener("submit", async (event) => {
            const form = event.target.closest && event.target.closest(".bvt-note");
            if (!form) { return; }
            event.preventDefault();
            const root = form.closest(".bvt");
            const t = now(root);
            const input = form.querySelector("input[name=note]");
            const said = form.querySelector(".bvt-note-said");
            const note = input.value.trim();
            if (!note) { return; }
            const endpoint = form.getAttribute("data-endpoint");
            if (!endpoint) {
              const row = "| " + time(Math.max(1, t)) + " | " + note.replace(/\|/g, "/") + " | |";
              try { await navigator.clipboard.writeText(row); said.textContent = "Copied: " + row; } catch (error) { said.textContent = row; }
              return;
            }
            said.textContent = "Writing...";
            try {
              const response = await fetch(endpoint, { method: "POST", headers: { "Content-Type": "application/json" }, body: JSON.stringify({ at: t, note: note }) });
              const written = await response.json();
              if (!response.ok) { said.textContent = written.error || response.statusText; return; }
              said.textContent = "Added to " + written.file + ", line " + written.line + (written.picture ? ", with " + written.picture : "");
              input.value = "";
              const lane = root.querySelector('.bvt-lane[data-lane="note"] .bvt-track');
              if (lane) {
                const block = document.createElement("button");
                block.type = "button";
                block.className = "bvt-block";
                block.style.left = (Math.min(t, duration(root)) / duration(root) * 100) + "%";
                block.style.width = (1 / duration(root) * 100) + "%";
                block.setAttribute("data-at", String(t));
                block.setAttribute("data-end", String(t + 1));
                block.setAttribute("data-at-line", String(written.line));
                block.setAttribute("data-file", written.path || "");
                block.title = time(t) + " Note: " + note;
                block.appendChild(document.createElement("span")).textContent = note;
                lane.appendChild(block);
              }
            } catch (error) {
              said.textContent = "Not written: " + error;
            }
          });
          window.addEventListener("resize", () => { for (const root of document.querySelectorAll(".bvt")) { show(root, now(root)); } });
        })();
        """;

    /// <summary>
    /// A page of its own hands a line to whatever hosts it: Visual Studio's or the Presenter's WebView2 and VS Code's
    /// webview get <c>{type: "open", file, line}</c>; a frame its parent; a plain browser has the block's link.
    /// </summary>
    public static string HostBridge { get; } = """
        (function () {
          let vscode = null;
          document.addEventListener("bruinet-open", (event) => {
            const message = { type: "open", file: event.detail.file, line: event.detail.line };
            if (window.chrome && window.chrome.webview) { window.chrome.webview.postMessage(message); return; }
            if (typeof acquireVsCodeApi === "function") { vscode = vscode || acquireVsCodeApi(); vscode.postMessage(message); return; }
            if (window.parent && window.parent !== window) { window.parent.postMessage(message, "*"); }
          });
        })();
        """;
}
