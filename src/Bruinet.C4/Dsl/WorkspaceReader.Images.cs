using Bruinet.C4.Models;
using Bruinet.C4.Syntax;

namespace Bruinet.C4.Dsl;

// Ported from com.structurizr.dsl.CustomViewParser, ImageViewParser and ImageViewContentParser, and the diagram
// importers of com.structurizr.importer.diagrams (Structurizr, Apache 2.0), modified: nothing is fetched or drawn by a
// server; an image view keeps its source, its file or the key of the view it shows.
internal sealed partial class WorkspaceReader
{
    private const string PngFormat = "png";
    private const string SvgFormat = "svg";

    // custom [key] [title] [description] {
    private CustomView NewCustomView(IReadOnlyList<string> tokens)
    {
        if (tokens.Count > 4)
        {
            throw new ModelException(Codes.WrongArguments, "Too many tokens, expected: custom [key] [title] [description] {");
        }

        var view = workspace.AddView(new CustomView(Model), Key(tokens, 1), "Custom");
        view.Title = Description(tokens, 2);
        return view;
    }

    // image <*|element identifier> [key] {
    private void ReadImageView(Statement statement, IReadOnlyList<string> tokens)
    {
        ImageView view = null!;
        At(statement, () =>
        {
            if (tokens.Count > 3)
            {
                throw new ModelException(Codes.WrongArguments, "Too many tokens, expected: image <*|element identifier> [key] {");
            }

            var scope = Arg(tokens, 1);
            var element = scope == "*" ? null : identifiers.Get(scope) as Element ?? throw Unknown(scope, $"The element \"{scope}\" does not exist");
            view = workspace.AddView(new ImageView(element), Key(tokens, 2), "Image");
            view.Written = Span(statement);
        });

        Each(statement, s => ReadImageStatement(s, view));
    }

    private void ReadImageStatement(Statement statement, ImageView view)
    {
        if (ReadViewCommon(statement, view))
        {
            return;
        }

        var tokens = Values(statement);
        var kind = tokens[0].ToLowerInvariant();
        switch (kind)
        {
            case "light":
            case "dark":
                // The content for one color scheme; Bruinet.C4 keeps the last one read.
                Each(statement, s => ReadImageStatement(s, view));
                return;
            case "plantuml":
            case "mermaid":
            case "image":
                At(statement, () => ImportImage(statement, view, kind, null, Grammar(tokens, 1, $"{kind} <source|file|viewKey>")));
                return;
            case "kroki":
                At(statement, () => ImportImage(statement, view, kind, Arg(tokens, 1), Grammar(tokens, 2, "kroki <format> <source|file>")));
                return;
            default:
                throw Unexpected(statement, "plantuml, mermaid, kroki, image, light, dark, title, description, properties");
        }
    }

    private static string Grammar(IReadOnlyList<string> tokens, int index, string grammar)
    {
        if (tokens.Count <= index)
        {
            throw new ModelException(Codes.WrongArguments, "Expected: " + grammar);
        }

        return tokens.Count > index + 1 ? throw new ModelException(Codes.WrongArguments, "Too many tokens, expected: " + grammar) : tokens[index];
    }

    private void ImportImage(Statement statement, ImageView view, string kind, string? format, string source)
    {
        view.Kind = kind;
        view.Format = format;
        view.Source = null;
        view.File = null;
        view.ViewKey = null;
        if (source.Contains('\n', StringComparison.Ordinal) && kind != "image")
        {
            view.Source = source;
        }
        else if (kind is "plantuml" or "mermaid" && workspace.View(source) is ModelView shown)
        {
            view.ViewKey = shown.Key;
            view.Title = string.IsNullOrEmpty(shown.Title) ? shown.Key : shown.Title;
            view.Description = shown.Description;
        }
        else if (source.StartsWith("https://", StringComparison.OrdinalIgnoreCase) || source.StartsWith("http://", StringComparison.OrdinalIgnoreCase))
        {
            throw new ModelException(Codes.IncludeUrl, $"An image view from a URL is not read by Bruinet.C4: {source}");
        }
        else
        {
            var path = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(Span(statement).File) ?? string.Empty, source));
            if (options.Root is { } root && !Inside(path, root))
            {
                throw new ModelException(Codes.IncludeMissing, $"{path} is outside {root}");
            }

            if (!System.IO.File.Exists(path))
            {
                throw new ModelException(Codes.IncludeMissing, $"The file at {source} does not exist");
            }

            view.File = source;
            view.Title = Path.GetFileName(path);
            if (kind != "image")
            {
                view.Source = System.IO.File.ReadAllText(path);
            }
        }

        view.ContentType = kind switch
        {
            "image" => ImageContentType(view.File!),
            "kroki" => Server(view, "kroki", PngFormat),
            _ => Server(view, kind, SvgFormat),
        };
        if (kind == "plantuml" && view.Source is { } plantuml)
        {
            PlantUmlTitle(view, plantuml);
        }
    }

    // Upstream's importers need a server and a format, from the view's properties or those of views.
    private string Server(ImageView view, string kind, string defaultFormat)
    {
        if (string.IsNullOrEmpty(Property(view, kind + ".url")))
        {
            var name = kind switch { "plantuml" => "PlantUML", "mermaid" => "Mermaid", _ => "Kroki" };
            throw new ModelException(Codes.ImageNotImported, $"Please define a view/viewset property named {kind}.url to specify your {name} server");
        }

        var format = Property(view, kind + ".format");
        format = string.IsNullOrEmpty(format) ? defaultFormat : format;
        return format switch
        {
            PngFormat => "image/png",
            SvgFormat => "image/svg+xml",
            _ => throw new ModelException(Codes.ImageNotImported, $"Expected a format of {PngFormat} or {SvgFormat}"),
        };
    }

    private string? Property(View view, string name) =>
        view.Properties.TryGetValue(name, out var value) ? value : workspace.ViewProperties.GetValueOrDefault(name);

    private static string ImageContentType(string file) => Path.GetExtension(file).ToLowerInvariant() switch
    {
        ".png" => "image/png",
        ".svg" => "image/svg+xml",
        ".jpg" or ".jpeg" => "image/jpeg",
        ".gif" => "image/gif",
        _ => throw new ModelException(Codes.ImageNotImported, $"{file} is not a supported image file."),
    };

    // A PlantUML source's `title` line titles the view.
    private static void PlantUmlTitle(ImageView view, string source)
    {
        foreach (var line in source.Split('\n'))
        {
            if (!line.StartsWith("title ", StringComparison.Ordinal))
            {
                continue;
            }

            var title = line["title ".Length..].TrimEnd('\r');
            if (title.StartsWith("<size:", StringComparison.Ordinal))
            {
                title = title[(title.IndexOf('>', StringComparison.Ordinal) + 1)..];
                var end = title.IndexOf("</size>", StringComparison.Ordinal);
                title = end >= 0 ? title[..end] : title;
            }

            view.Title = title;
        }
    }
}
