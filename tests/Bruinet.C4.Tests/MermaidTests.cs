using System.Net;
using System.Text;
using Bruinet.C4.Dsl;
using Bruinet.C4.Mermaid;
using Bruinet.C4.Models;
using Bruinet.C4.Tests.Mermaid;
using Xunit;
using Line = Bruinet.C4.Tests.Mermaid.Line;

namespace Bruinet.C4.Tests;

// Step 4 of the C4 port: every view of every example that reads is drawn by the pinned Mermaid without an error, and
// what Mermaid's parser read from the drawing is what the view holds: each element once, in the boundary of its parent
// and its group, each relationship with its description and technology, and a dynamic view's steps in their order.
public sealed class MermaidTests(MermaidPage page) : IClassFixture<MermaidPage>
{
    private static readonly string Root = Path.Combine(AppContext.BaseDirectory, "Structurizr", "dsl");

    [Fact]
    public async Task Every_view_of_the_examples_draws_what_it_holds()
    {
        var known = ModelTests.KnownFailing();
        var problems = new List<string>();
        var drawn = 0;
        var views = 0;
        var pages = Path.Combine(AppContext.BaseDirectory, "actual", "mermaid");
        Directory.CreateDirectory(pages);
        foreach (var file in ModelTests.Workspaces().Where(f => !known.ContainsKey(f)))
        {
            var workspace = Read(file);
            var aliases = MermaidWriter.Aliases(workspace);
            var diagrams = MermaidWriter.Write(workspace);
            views += workspace.Views.Count;
            foreach (var view in diagrams)
            {
                drawn++;
                if (view.Source.Length == 0)
                {
                    // A picture Mermaid does not draw has its finding instead.
                    problems.AddRange(view.Findings.Where(f => f.Code != Bruinet.C4.Syntax.Codes.PictureNotDrawn.Id).Select(f => $"{file} {view.View.Key}: {f.Message}"));
                    continue;
                }

                var picture = Path.Combine(pages, $"{file.Replace('/', '_')}.{view.View.Key}.png");
                var drawing = await page.DrawAsync(view.Source, picture);
                problems.AddRange(Check(workspace, view, drawing, aliases).Select(p => $"{file} {view.View.Key}: {p}"));
            }

            await File.WriteAllTextAsync(Path.Combine(pages, Path.ChangeExtension(file.Replace('/', '_'), ".html")), Page(file, diagrams));
        }

        Assert.True(problems.Count == 0, string.Join("\n", problems));
        Assert.Equal(views, drawn);
    }

    // Names and descriptions keep their angle brackets, ampersands and commas in the drawing; a straight quote, which
    // Mermaid's C4 cannot show, becomes a curly one, and a line break a space.
    [Fact]
    public async Task Text_is_drawn_as_it_was_written()
    {
        var workspace = Workspace(""""
            model {
                a = person "Ann \"the admin\"" """
                    Reads a < b
                    & more
                """
                s = softwareSystem "S, with a comma" "Does (things)."
                a -> s "Uses \"it\"" "HTTPS & TLS"
            }
            views {
                systemContext s "Context" {
                    include *
                }
            }
            """");
        var view = Assert.Single(MermaidWriter.Write(workspace));

        var drawing = await page.DrawAsync(view.Source);

        Assert.Null(drawing.Error);
        var texts = string.Join(" ", drawing.Texts);
        foreach (var text in new[] { "Ann \u201Cthe admin\u201D", "Reads a < b & more", "S, with a comma", "Does (things).", "Uses \u201Cit\u201D", "HTTPS & TLS" })
        {
            Assert.True(texts.Contains(text, StringComparison.Ordinal), $"{text} not in: {string.Join(" / ", drawing.Texts.Distinct())}");
        }
    }

    // Mermaid keeps one line per pair: two relationships share it, and the drawing says so.
    [Fact]
    public async Task Two_relationships_between_a_pair_share_one_line()
    {
        var workspace = Workspace("""
            model {
                a = person "A" "Uses things."
                s = softwareSystem "S" "Does things."
                a -> s "Reads" "HTTPS"
                a -> s "Writes" "SQL"
            }
            views {
                systemContext s "Context" {
                    include *
                }
            }
            """);
        var view = Assert.Single(MermaidWriter.Write(workspace));

        var line = Assert.Single((await page.DrawAsync(view.Source)).Lines);

        Assert.Equal("Reads; Writes", line.Label);
        Assert.Equal("HTTPS, SQL", line.Technology);
        Assert.Equal("C4202", Assert.Single(view.Findings).Code);
    }

    // A dynamic view numbered 1, 2, 3 is a C4Dynamic, Mermaid's numbers being its orders; a parallel one, or one with a
    // step back between two elements, writes its orders in the labels.
    [Theory]
    [InlineData("a -> s \"Asks\"\n        a -> t \"Asks too\"", "C4Dynamic", "Asks|Asks too")]
    [InlineData("a -> s \"Asks\"\n        s -> a \"Answers\"", "C4Context", "1: Asks; \u2190 2: Answers")]
    [InlineData("{\n            a -> s \"Asks\"\n        }\n        {\n            a -> t \"Asks too\"\n        }", "C4Context", "1: Asks|1: Asks too")]
    public async Task A_dynamic_view_keeps_its_orders(string steps, string kind, string labels)
    {
        var workspace = Workspace($$"""
            model {
                a = person "A" "Uses things."
                s = softwareSystem "S" "Does things."
                t = softwareSystem "T" "Does other things."
                a -> s "Asks"
                a -> t "Asks too"
                s -> a "Answers"
            }
            views {
                dynamic * "Steps" {
                    {{steps}}
                }
            }
            """);
        var view = Assert.Single(MermaidWriter.Write(workspace));

        var drawing = await page.DrawAsync(view.Source);

        Assert.Null(drawing.Error);
        Assert.Equal(kind, view.Kind);
        Assert.Equal(labels.Split('|'), drawing.Lines.Select(l => l.Label));
    }

    // The components !components finds in the shop's code are drawn with the lines between them.
    [Fact]
    public async Task The_components_found_in_code_are_drawn()
    {
        var file = Path.Combine(AppContext.BaseDirectory, "Components", "shop.dsl");
        var options = new ReadOptions(AllowCode: true, Code: new Bruinet.C4.Scripts.CSharpCode());
        var workspace = WorkspaceReader.Read(Bruinet.C4.Syntax.DslSyntax.Parse(file), options).Workspace!;
        var view = Assert.Single(MermaidWriter.Write(workspace));

        var drawing = await page.DrawAsync(view.Source, Path.Combine(AppContext.BaseDirectory, "actual", "mermaid", "shop.Components.png"));

        Assert.Empty(Check(workspace, view, drawing, MermaidWriter.Aliases(workspace)));
        Assert.Equal(3, drawing.Lines.Count);
    }

    // A Cylinder is drawn as Db and a Pipe as Queue, by the style of a tag the element has; the last style read wins,
    // and a dark one is not read.
    [Fact]
    public async Task A_cylinder_is_a_Db_and_a_pipe_a_Queue()
    {
        var workspace = Workspace("""
            model {
                s = softwareSystem "S" "Sells." {
                    db = container "Db" "Holds." "SQL" "Store"
                    q = container "Q" "Queues." "Bus" "Bus"
                    api = container "Api" "Serves." "C#"
                }
                p = softwareSystem "P" "Pays." "Store"
                api -> db "Reads" "SQL"
                api -> q "Sends" "AMQP"
                api -> p "Pays" "HTTPS"
            }
            views {
                container s "Containers" {
                    include *
                }
                styles {
                    element "Store" {
                        shape Box
                    }
                    element "Store" {
                        shape Cylinder
                    }
                    element "Bus" {
                        shape Pipe
                    }
                    dark {
                        element "Element" {
                            shape Pipe
                        }
                    }
                }
            }
            """);
        var view = Assert.Single(MermaidWriter.Write(workspace));

        var drawing = await page.DrawAsync(view.Source);

        Assert.Null(drawing.Error);
        Assert.Contains("ContainerDb(db,", view.Source, StringComparison.Ordinal);
        Assert.Contains("ContainerQueue(q,", view.Source, StringComparison.Ordinal);
        Assert.Contains("Container(api,", view.Source, StringComparison.Ordinal);
        Assert.Contains("SystemDb_Ext(p,", view.Source, StringComparison.Ordinal);
    }

    // Mermaid has no shape for an infrastructure node: a container, with its kind in the technology.
    [Fact]
    public async Task An_infrastructure_node_is_drawn_as_a_container()
    {
        var workspace = Workspace("""
            model {
                s = softwareSystem "S" "Does things." {
                    c = container "C" "Holds things." "C#"
                }
                live = deploymentEnvironment "Live" {
                    deploymentNode "Server" "Runs things." "Linux" {
                        dns = infrastructureNode "DNS" "Routes things." "Route 53"
                        containerInstance c
                    }
                }
            }
            views {
                deployment s live "Live" {
                    include *
                }
            }
            """);
        var view = Assert.Single(MermaidWriter.Write(workspace));

        var drawing = await page.DrawAsync(view.Source);

        Assert.Null(drawing.Error);
        var dns = Assert.Single(drawing.Shapes, s => s.Label == "DNS");
        Assert.Equal("Infrastructure Node: Route 53", dns.Technology);
        Assert.Equal("C4204", Assert.Single(view.Findings).Code);
    }

    // $link is the element's URL, else the view that shows its insides; Mermaid keeps it and draws no link yet.
    [Fact]
    public async Task A_link_goes_to_the_url_or_the_view_inside()
    {
        var workspace = Workspace("""
            model {
                a = person "A" "Uses things." {
                    url https://example.com/a
                }
                s = softwareSystem "S" "Does things." {
                    c = container "C" "Holds things." "C#"
                }
                a -> s "Uses" "HTTPS"
            }
            views {
                systemContext s "Context" {
                    include *
                }
                container s "Containers" {
                    include *
                }
            }
            """);
        var context = MermaidWriter.Write(workspace)[0];

        var shapes = (await page.DrawAsync(context.Source)).Shapes;

        Assert.Equal("https://example.com/a", shapes.Single(s => s.Alias == "a").Link);
        Assert.Equal("#Containers", shapes.Single(s => s.Alias == "s").Link);
    }

    private static Workspace Read(string file)
    {
        var (workspace, diagnostics) = DslCheck.Check(Path.Combine(Root, file), file == "iso-8859.dsl" ? Encoding.Latin1 : null);
        Assert.True(workspace is not null, $"{file}: {string.Join("; ", diagnostics)}");
        return workspace;
    }

    private static Workspace Workspace(string body)
    {
        using var folder = new Folder();
        folder.Write("workspace.dsl", "workspace {\n" + body + "\n}\n");
        var (workspace, diagnostics) = DslCheck.Check(folder.Path("workspace.dsl"));
        Assert.True(workspace is not null, string.Join("; ", diagnostics));
        return workspace;
    }

    // What Mermaid read, against what the view holds.
    private static IEnumerable<string> Check(Workspace workspace, MermaidView view, Drawing drawing, IReadOnlyDictionary<Element, string> aliases)
    {
        if (drawing.Error is not null)
        {
            return ["Mermaid: " + drawing.Error];
        }

        if (view.View is ImageView { ViewKey: null })
        {
            // Mermaid source, drawn as written.
            return [];
        }

        var (model, elements, relationships) = Held(workspace, view.View);
        return Elements(model, elements, drawing, aliases).Concat(Lines(model, view, relationships, drawing, aliases));
    }

    private static IEnumerable<string> Elements(ModelView model, List<Element> elements, Drawing drawing, IReadOnlyDictionary<Element, string> aliases)
    {
        var boxes = drawing.Shapes.ToDictionary(s => s.Alias, s => (s.Label, s.Parent));
        foreach (var boundary in drawing.Boundaries)
        {
            boxes[boundary.Alias] = (boundary.Label, boundary.Parent);
        }

        foreach (var element in elements)
        {
            var alias = aliases[element];
            if (!boxes.TryGetValue(alias, out var box))
            {
                yield return $"{element} is not drawn";
                continue;
            }

            if (!Decode(box.Label).StartsWith(Flat(element.Name), StringComparison.Ordinal))
            {
                yield return $"{element} is drawn as \"{box.Label}\"";
            }

            var around = Around(alias, boxes);
            if (element.Parent is { } parent && boxes.ContainsKey(aliases[parent]) && !around.Contains(aliases[parent]))
            {
                yield return $"{element} is not inside {parent}";
            }

            if (!string.IsNullOrEmpty(element.Group) && model is not DeploymentView
                && !around.Any(a => drawing.Boundaries.Any(b => b.Alias == a && b.Type == "group" && element.Group.EndsWith(Decode(b.Label), StringComparison.Ordinal))))
            {
                yield return $"{element} is not inside its group {element.Group}";
            }

            if (element.Url is { } url && drawing.Shapes.FirstOrDefault(s => s.Alias == alias) is { } shape && shape.Link != url)
            {
                yield return $"{element} links to {shape.Link}, not {url}";
            }

            if (External(model, element) is { } external && drawing.Shapes.FirstOrDefault(s => s.Alias == alias) is { } drawn
                && drawn.Type.StartsWith("external_", StringComparison.Ordinal) != external)
            {
                yield return $"{element} is drawn as {drawn.Type}";
            }
        }

        var known = elements.Select(e => aliases[e]).ToHashSet(StringComparer.Ordinal);
        var parents = elements.SelectMany(Ancestors).Select(e => aliases[e]).ToHashSet(StringComparer.Ordinal);
        foreach (var extra in boxes.Keys.Where(a => !known.Contains(a) && !parents.Contains(a) && !a.StartsWith("group_", StringComparison.Ordinal)))
        {
            yield return $"{extra} is drawn but not in the view";
        }
    }

    private static IEnumerable<string> Lines(ModelView model, MermaidView view, List<RelationshipView> relationships, Drawing drawing, IReadOnlyDictionary<Element, string> aliases)
    {
        var dynamic = model is DynamicView;
        var pairs = relationships.Select(r => (Step: r, Ends: dynamic && r.Response ? (r.Relationship.Destination, r.Relationship.Source) : (r.Relationship.Source, r.Relationship.Destination))).ToList();
        // Mermaid draws no line to a boundary: such a relationship is left out, and the drawing says so.
        var boundaries = drawing.Boundaries.Select(b => b.Alias).ToHashSet(StringComparer.Ordinal);
        var toBoundary = pairs.Where(p => boundaries.Contains(aliases[p.Ends.Item1]) || boundaries.Contains(aliases[p.Ends.Item2])).ToList();
        if (toBoundary.Count != view.Findings.Count(f => f.Code == "C4205"))
        {
            yield return $"{toBoundary.Count} relationships to a boundary, {view.Findings.Count(f => f.Code == "C4205")} findings";
        }

        pairs = [.. pairs.Except(toBoundary)];
        // One line per pair of elements, either way.
        var lines = drawing.Lines.ToList();
        var unordered = pairs.Select(p => Unordered(aliases[p.Ends.Item1], aliases[p.Ends.Item2])).Distinct().Count();
        if (lines.Count != unordered)
        {
            yield return $"{lines.Count} lines for {unordered} pairs";
        }

        foreach (var (step, (from, to)) in pairs)
        {
            var line = lines.FirstOrDefault(l => Unordered(l.From, l.To) == Unordered(aliases[from], aliases[to]));
            var description = string.IsNullOrEmpty(step.Description) ? step.Relationship.Description : step.Description;
            if (line is null)
            {
                yield return $"no line from {from} to {to}";
            }
            else if (!Decode(line.Label).Contains(Flat(description), StringComparison.Ordinal) || !Decode(line.Technology).Contains(Flat(step.Relationship.Technology), StringComparison.Ordinal))
            {
                yield return $"the line from {from} to {to} says \"{line.Label}\" [{line.Technology}]";
            }
            else if (dynamic && view.Kind == "C4Dynamic" && lines.IndexOf(line) + 1 != int.Parse(step.Order!, System.Globalization.CultureInfo.InvariantCulture))
            {
                yield return $"step {step.Order} from {from} to {to} is numbered {lines.IndexOf(line) + 1}";
            }
            else if (dynamic && view.Kind != "C4Dynamic" && !line.Label.Contains(step.Order + ":", StringComparison.Ordinal))
            {
                yield return $"step {step.Order} from {from} to {to} has no order in \"{line.Label}\"";
            }
        }
    }

    private static (string, string) Unordered(string one, string other) => string.CompareOrdinal(one, other) < 0 ? (one, other) : (other, one);

    // A view's elements and relationships; a filtered view's are its base view's, kept or left out by their tags.
    private static (ModelView Model, List<Element> Elements, List<RelationshipView> Relationships) Held(Workspace workspace, View view)
    {
        if (view is ImageView { ViewKey: { } key })
        {
            view = workspace.View(key)!;
        }

        if (view is not FilteredView filtered)
        {
            var modelView = (ModelView)view;
            return (modelView, [.. modelView.Elements], [.. modelView.Relationships]);
        }

        var based = (ModelView)workspace.View(filtered.BaseViewKey)!;
        bool Kept(ModelItem item) => filtered.Tags.Any(item.HasTag) == (filtered.Mode == FilterMode.Include);
        return (based, [.. based.Elements.Where(Kept)],
            [.. based.Relationships.Where(r => Kept(r.Relationship) && Kept(r.Relationship.Source) && Kept(r.Relationship.Destination))]);
    }

    // The boundaries a box is in, nearest first.
    private static List<string> Around(string alias, Dictionary<string, (string Label, string Parent)> boxes)
    {
        var around = new List<string>();
        for (var parent = boxes[alias].Parent; boxes.ContainsKey(parent) && !around.Contains(parent); parent = boxes[parent].Parent)
        {
            around.Add(parent);
        }

        return around;
    }

    private static IEnumerable<Element> Ancestors(Element element)
    {
        for (var parent = element.Parent; parent is not null; parent = parent.Parent)
        {
            yield return parent;
        }
    }

    // Whether the element is of another software system than the view's; null where that does not apply.
    private static bool? External(ModelView model, Element element)
    {
        if (model is DeploymentView or SystemLandscapeView || model.SoftwareSystem is not { } scope)
        {
            return null;
        }

        return element switch
        {
            Models.SoftwareSystem system => system != scope,
            Models.Container container => container.SoftwareSystem != scope,
            Component component => component.Container.SoftwareSystem != scope,
            _ => null,
        };
    }

    // The text Mermaid read, with straight quotes back.
    private static string Decode(string text) => text.Replace('\u201C', '"').Replace('\u201D', '"');

    private static string Flat(string? text) => (text ?? string.Empty).ReplaceLineEndings(" ");

    // A page that draws every view of a workspace with the pinned Mermaid, for a look in the browser.
    private static string Page(string file, IReadOnlyList<MermaidView> views)
    {
        var html = new StringBuilder();
        html.Append("<!DOCTYPE html><html><head><meta charset=\"utf-8\"><title>").Append(WebUtility.HtmlEncode(file)).Append("</title>")
            .Append("<script src=\"../../Mermaid/mermaid.min.js\"></script></head><body><h1>").Append(WebUtility.HtmlEncode(file)).Append("</h1>");
        foreach (var view in views)
        {
            html.Append("<h2 id=\"").Append(WebUtility.HtmlEncode(view.View.Key)).Append("\">").Append(WebUtility.HtmlEncode(view.View.Key)).Append(" (").Append(view.Kind).Append(")</h2>");
            foreach (var finding in view.Findings)
            {
                html.Append("<p><code>").Append(finding.Code).Append("</code> ").Append(WebUtility.HtmlEncode(finding.Message)).Append("</p>");
            }

            html.Append("<pre class=\"mermaid\">").Append(WebUtility.HtmlEncode(view.Source)).Append("</pre>");
        }

        html.Append("<script>mermaid.initialize({ startOnLoad: true, securityLevel: 'strict' });</script></body></html>");
        return html.ToString();
    }
}
