using System.Globalization;
using System.Text;
using System.Text.Json;

namespace Bruinet.Narrator;

// A drawing beside a scene (Beside: flow.svg): a still of it for the start and for each step that shows something
// (the Show column), each part in the state it has after everything shown so far. The stills are the pane's shots,
// so the pane is switched as a file's is.
internal static class BddPaneDrawing
{
    private const string Lit = "drop-shadow(0 0 10px var(--slide-accent))";
    private const string Grey = "grayscale(1)";

    // What a part was told so far; null where nothing was said, so the drawing's own look stays.
    internal sealed record Part(double? Strength = null, string? Filter = null, string? Onto = null, int Moved = 0);

    internal static bool IsDrawn(BddScenePane? pane) => pane is { Shots.Count: > 0 } && pane.Shots.All(shot => IsPage(shot.File));

    internal static bool IsPage(string file) => file.EndsWith(".html", StringComparison.OrdinalIgnoreCase);

    // Before the first step: a part that some step brings in by its plain id is not there yet.
    internal static Dictionary<string, Part> Start(IEnumerable<BddVideoLine> lines)
        => lines.SelectMany(line => line.Show).Where(item => item.Verb == BddBuildVerb.In).Select(item => item.Id).Distinct(StringComparer.Ordinal)
            .ToDictionary(id => id, _ => new Part(Strength: 0), StringComparer.Ordinal);

    internal static void Apply(Dictionary<string, Part> parts, IReadOnlyList<BddBuildItem> show, ref int moves)
    {
        foreach (var item in show)
        {
            var part = parts.GetValueOrDefault(item.Id) ?? new Part();
            parts[item.Id] = item.Verb switch
            {
                BddBuildVerb.In => part with { Strength = 1 },
                BddBuildVerb.Out => part with { Strength = 0, Filter = "none" },
                BddBuildVerb.Dim => part with { Strength = BddSlideCues.DimStrength, Filter = "none" },
                BddBuildVerb.Lit => part with { Strength = 1, Filter = Lit },
                BddBuildVerb.Grey => part with { Filter = Grey },
                BddBuildVerb.To => part with { Onto = item.Target, Moved = ++moves },
                _ => part with { Onto = null },
            };
        }
    }

    // The scene's timeline with the drawing's pane: the pages written into its folder, one from each moment on.
    internal static BddSceneTimeline WithPane(string folder, BddSceneTimeline timeline, string drawing, BddVideoScenePlan plan)
    {
        var svg = BddDrawing.Inline(drawing);
        var parts = Start(plan.Scene.Lines);
        var moves = 0;
        var shots = new List<BddPaneShot>();
        void Shot(double from)
        {
            var name = $"beside-{shots.Count + 1:00}.html";
            File.WriteAllText(Path.Combine(folder, name), Page(svg, parts, plan.Scene.Without));
            shots.Add(new BddPaneShot(from, name));
        }

        Directory.CreateDirectory(folder);
        Shot(0);
        foreach (var step in timeline.Steps)
        {
            if (plan.Says.TryGetValue(step.Line, out var line) && line.Show.Count > 0)
            {
                Apply(parts, line.Show, ref moves);
                Shot(step.Start);
            }
        }

        return timeline with { Beside = new BddScenePane(Path.GetFileName(drawing), shots) { Recorded = timeline.Beside?.Recorded } };
    }

    // A scene that had a drawing beside it and has none now: its recorded picture again.
    internal static BddSceneTimeline Without(BddSceneTimeline timeline)
        => timeline.Beside is { Recorded: { } recorded }
            ? timeline with { Video = recorded.Video, Width = recorded.Width, Height = recorded.Height, Source = recorded.Source, Beside = null }
            : timeline with { Beside = null };

    // The pane's page: the drawing in the page itself, in a slide's colours, each part as it is left. A part that
    // moved is put on its place before the page says it is ready, in the order the parts moved.
    internal static string Page(string svg, IReadOnlyDictionary<string, Part> parts, IReadOnlyList<string>? without = null)
    {
        var css = new StringBuilder(BddDrawing.Without(without ?? []));
        foreach (var (id, part) in parts.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            var rules = new List<string>();
            if (part.Strength is { } strength)
            {
                rules.Add(string.Create(CultureInfo.InvariantCulture, $"opacity: {strength:0.##};"));
            }

            if (part.Filter is { } filter)
            {
                rules.Add($"filter: {filter};");
            }

            if (rules.Count > 0)
            {
                css.Append(CultureInfo.InvariantCulture, $"#{BddSlideCues.CssId(id)} {{ {string.Join(' ', rules)} }}\n");
            }
        }

        var moves = parts.Where(pair => pair.Value.Onto is not null).OrderBy(pair => pair.Value.Moved)
            .Select(pair => $"[{JsonSerializer.Serialize(pair.Key)},{JsonSerializer.Serialize(pair.Value.Onto)}]").ToList();
        var script = moves.Count == 0 ? string.Empty : $$"""
            <script>
            (() => {
              const moves = [{{string.Join(",", moves)}}];
            {{BddSlideCues.Distance}}
              const place = () => {
                for (const [id, target] of moves) {
                  const part = document.getElementById(id), other = document.getElementById(target);
                  if (!part || !other) { continue; }
                  const [dx, dy] = distance(part, other);
                  part.style.translate = `${dx}px ${dy}px`;
                }
              };
              window.bruinetReady = document.fonts.ready.then(place);
            })();
            </script>
            """;

        return $$"""
            <!DOCTYPE html>
            <html><head><meta charset="utf-8"><style>
            :root { --slide-background: #0f1b2d; --slide-foreground: #ffffff; --slide-muted: #a9b8cc; --slide-accent: #e4002b; --slide-panel: #182840; }
            html, body { margin: 0; height: 100%; background: var(--slide-background); color: var(--slide-foreground); font-family: 'Segoe UI', 'Helvetica Neue', Arial, sans-serif; overflow: hidden; }
            main { box-sizing: border-box; height: 100%; padding: 32px; display: flex; align-items: center; justify-content: center; }
            main > svg { width: 100%; height: 100%; }
            {{css}}</style></head><body><main>
            {{svg}}
            </main>{{script}}</body></html>
            """;
    }

    // What video check says of a scene's Show column and the drawing it is for.
    internal static void Check(BddVideoScene scene, string scriptFolder, Action<BddDiagnosticSeverity, string, string, int> report)
    {
        if (!BddSlidePictures.IsDrawing(scene.Beside))
        {
            if (scene.Without.Count > 0)
            {
                report(BddDiagnosticSeverity.Error, BddSlideCheck.BuildCode, $"Without leaves parts of a drawing beside the scene out: '{scene.Name}' has no 'Beside: <drawing>.svg'.", scene.WithoutLine);
            }

            if (scene.ShowLine is { } column)
            {
                report(BddDiagnosticSeverity.Error, BddSlideCheck.BuildCode, $"Show says what the parts of a drawing beside the scene do at a step: '{scene.Name}' has no 'Beside: <drawing>.svg'.", column);
            }

            return;
        }

        var path = Path.GetFullPath(Path.Combine(scriptFolder, scene.Beside!));
        if (!File.Exists(path))
        {
            report(BddDiagnosticSeverity.Error, BddSlideCheck.NoImageCode, $"No drawing '{scene.Beside}' beside the file ({scriptFolder}).", scene.Line);
            return;
        }

        var text = File.ReadAllText(path);
        BddSlideCheck.CheckParts(scene.Lines.SelectMany(line => line.Show.Select(item => (item, line.Line))), $"'{scene.Beside}'", string.Empty, id => BddSlideCheck.HasId(text, id), "show", report);
        BddSlideCheck.CheckWithout(scene.Without, scene.WithoutLine, scene.Lines.SelectMany(line => line.Show), $"'{scene.Beside}'", "Show", id => BddSlideCheck.HasId(text, id), report);
        BddSlideCheck.CheckHeld(path, scene.Line, report);
    }
}
