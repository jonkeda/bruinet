namespace Bruinet.C4.Models;

// Ported from com.structurizr.view.ElementStyle and Styles.findElementStyle (Structurizr, Apache 2.0), modified: of a
// style only the shape is kept, the one thing Mermaid's C4 draws (as Db or Queue). Themes are not fetched, so a theme's
// shapes are not known.
public sealed class ElementStyle(string tag, string? colorScheme = null)
{
    public string Tag { get; } = tag.Trim();

    // light or dark; null for both.
    public string? ColorScheme { get; } = colorScheme;

    public string? Shape { get; set; }

    // The shape an element is drawn with in the light scheme: each of its tags in order (an instance's element's tags
    // first), each style of that tag in the order written, the last shape set wins; Box when none is.
    public static string ShapeOf(Element element, IEnumerable<ElementStyle> styles)
    {
        ArgumentNullException.ThrowIfNull(element);
        var all = styles.Where(s => s.ColorScheme is null or "light").ToList();
        var tags = element is StaticStructureElementInstance instance ? instance.Element.Tags.Concat(element.Tags) : element.Tags;
        var shape = "Box";
        foreach (var tag in tags)
        {
            foreach (var style in all.Where(s => s.Tag == tag.Trim() && s.Shape is not null))
            {
                shape = style.Shape!;
            }
        }

        return shape;
    }
}
