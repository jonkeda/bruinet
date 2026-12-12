using System.Text.Json.Nodes;

namespace Bruinet.WebForms.Reader;

/// <summary>One unit of the inventory: what the reader found, where, what it needs and where it answers.</summary>
internal sealed class Unit(string id, string kind, string module, string name, string file, int line)
{
    public string Id { get; } = id;

    public string Kind { get; } = kind;

    public string Module { get; } = module;

    public string Name { get; } = name;

    /// <summary>From the source's root, with forward slashes.</summary>
    public string File { get; } = file;

    public int Line { get; } = line;

    /// <summary>The units whose code it needs.</summary>
    public SortedSet<string> Code { get; } = new(StringComparer.Ordinal);

    /// <summary>The units whose address it only names: a link, a redirect, a route's name.</summary>
    public SortedSet<string> Links { get; } = new(StringComparer.Ordinal);

    /// <summary>The addresses it answers at, as the old app has them; empty when it answers at none.</summary>
    public SortedSet<string> At { get; } = new(StringComparer.Ordinal);

    public SortedDictionary<string, JsonNode?> Facts { get; } = new(StringComparer.Ordinal);

    /// <summary>Adds a value to a fact that is a list, making the list on first use.</summary>
    public void AddFact(string name, JsonNode? value)
    {
        if (!Facts.TryGetValue(name, out var list) || list is not JsonArray array)
        {
            array = [];
            Facts[name] = array;
        }

        array.Add(value);
    }

    public JsonObject ToJson()
    {
        var uses = new SortedSet<string>(Code.Concat(Links), StringComparer.Ordinal);
        uses.Remove(Id);
        var addresses = Links.Where(link => link != Id && !Code.Contains(link));
        var json = new JsonObject
        {
            ["id"] = Id,
            ["kind"] = Kind,
            ["namespace"] = Module,
            ["name"] = Name,
            ["file"] = File,
            ["line"] = Line,
            ["uses"] = Strings(uses),
            ["addresses"] = Strings(addresses),
            ["at"] = Strings(At),
        };
        if (Facts.Count > 0)
        {
            var facts = new JsonObject();
            foreach (var (key, value) in Facts)
            {
                facts[key] = value?.DeepClone();
            }

            json["facts"] = facts;
        }

        return json;
    }

    public static JsonArray Strings(IEnumerable<string> values) => [.. values.Select(value => (JsonNode)JsonValue.Create(value))];
}
