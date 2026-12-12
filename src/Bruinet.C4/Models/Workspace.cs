using Bruinet.C4.Syntax;
using System.Globalization;

namespace Bruinet.C4.Models;

// Ported from com.structurizr.Workspace and com.structurizr.view.ViewSet (Structurizr, Apache 2.0), modified.
public sealed class Workspace(string name, string description) : IDocumentable
{
    private readonly List<View> views = [];

    public string Name { get; set; } = name;

    public string Description { get; set; } = description;

    // The workspace statement, where a finding about the whole workspace is given.
    public SourceSpan? Written { get; set; }

    // configuration { scope landscape|softwaresystem }: null when it is not set.
    public string? Scope { get; set; }

    public SortedDictionary<string, string> Properties { get; } = new(StringComparer.Ordinal);

    // The element styles of the views block, in the order written.
    public List<ElementStyle> ElementStyles { get; } = [];

    // The properties of the views block: plantuml.url, mermaid.format and the like.
    public SortedDictionary<string, string> ViewProperties { get; } = new(StringComparer.Ordinal);

    public Model Model { get; } = new();

    public Documentation Documentation { get; } = new();

    public IReadOnlyList<View> Views => views;

    // Adds a view with its key, or with the next free generated key of its kind (SystemContext-001).
    public T AddView<T>(T view, string? key, string prefix)
        where T : View
    {
        if (string.IsNullOrEmpty(key))
        {
            view.IsGeneratedKey = true;
            var counter = 1;
            do
            {
                key = prefix + "-" + counter.ToString("000", CultureInfo.InvariantCulture);
                counter++;
            }
            while (views.Any(v => v.Key == key));
        }
        else if (views.Any(v => v.Key == key.Replace("/", "_", StringComparison.Ordinal)))
        {
            throw new ModelException(Codes.ViewKeyInUse, $"A view with the key {key} already exists.");
        }

        view.Key = key;
        views.Add(view);
        return view;
    }

    public View? View(string key) => views.FirstOrDefault(v => v.Key == key);
}
