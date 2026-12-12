using System.Globalization;

namespace Bruinet.C4.Models;

// Ported from com.structurizr.Workspace and com.structurizr.view.ViewSet (Structurizr, Apache 2.0), modified.
internal sealed class Workspace(string name, string description)
{
    private readonly List<View> views = [];

    public string Name { get; set; } = name;

    public string Description { get; set; } = description;

    public SortedDictionary<string, string> Properties { get; } = new(StringComparer.Ordinal);

    public Model Model { get; } = new();

    public IReadOnlyList<View> Views => views;

    // Adds a view with its key, or with the next free generated key of its kind (SystemContext-001).
    public T AddView<T>(T view, string? key, string prefix)
        where T : View
    {
        if (string.IsNullOrEmpty(key))
        {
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
            throw new ModelException($"A view with the key {key} already exists.");
        }

        view.Key = key;
        views.Add(view);
        return view;
    }

    public View? View(string key) => views.FirstOrDefault(v => v.Key == key);
}
