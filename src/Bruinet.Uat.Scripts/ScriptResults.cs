using System.Collections;
using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;
using Bruinet.Bdd.Runner;

namespace Bruinet.Uat.Scripts;

/// <summary>
/// A script's last expression as JSON and as text. Only plain data is walked (values, collections, records, anonymous
/// objects, tuples): any other object is its <c>ToString()</c>, since reading every getter of a page object or a control
/// would look up elements in the app. A page object of the suite is its controls, as a Step-through reads them.
/// </summary>
internal static class ScriptResults
{
    /// <summary>The most levels walked; deeper is <c>ToString()</c>.</summary>
    public const int Depth = 4;

    /// <summary>The most items of a collection kept.</summary>
    public const int Items = 200;

    /// <summary>The most characters of JSON kept; longer is given as text, cut.</summary>
    public const int Characters = 16 * 1024;

    public static (string? Json, string? Text, BddRunnerPageState? Page) Format(object? value, IUatScriptScope? scope)
    {
        if (value is null)
        {
            return (null, null, null);
        }

        if (scope?.Read(value) is { } page)
        {
            return (null, $"{page.Page}: {page.Controls.Count} controls", page);
        }

        var node = Node(value, Depth);
        var json = node?.ToJsonString() ?? "null";
        var text = value is string plain ? plain : json;
        return json.Length <= Characters
            ? (json, Cut(text), null)
            : (null, Cut(text), null);
    }

    private static string Cut(string text)
        => text.Length <= Characters ? text : string.Concat(text.AsSpan(0, Characters), $" … (cut at {Characters / 1024} KB)");

    private static JsonNode? Node(object? value, int depth)
    {
        switch (value)
        {
            case null:
                return null;
            case string or char or bool or Guid or DateTime or DateTimeOffset or TimeSpan or DateOnly or TimeOnly:
                return JsonValue.Create(value is DateTime or DateTimeOffset or TimeSpan or DateOnly or TimeOnly or Guid or char
                    ? Convert.ToString(value, CultureInfo.InvariantCulture)
                    : value);
            case Enum:
                return JsonValue.Create(value.ToString());
            case byte or sbyte or short or ushort or int or uint or long or ulong or float or double or decimal:
                return JsonValue.Create(value);
        }

        if (depth == 0)
        {
            return JsonValue.Create(Text(value));
        }

        if (value is IDictionary dictionary)
        {
            var map = new JsonObject();
            foreach (DictionaryEntry entry in dictionary)
            {
                if (map.Count == Items)
                {
                    map["…"] = $"first {Items} of {dictionary.Count}";
                    break;
                }

                map[Convert.ToString(entry.Key, CultureInfo.InvariantCulture) ?? "null"] = Node(entry.Value, depth - 1);
            }

            return map;
        }

        if (value is IEnumerable items)
        {
            var array = new JsonArray();
            var count = 0;
            foreach (var item in items)
            {
                if (count++ == Items)
                {
                    array.Add(JsonValue.Create($"… first {Items} kept"));
                    break;
                }

                array.Add(Node(item, depth - 1));
            }

            return array;
        }

        if (value is ITuple tuple)
        {
            var array = new JsonArray();
            for (var index = 0; index < tuple.Length; index++)
            {
                array.Add(Node(tuple[index], depth - 1));
            }

            return array;
        }

        if (!IsData(value.GetType()))
        {
            return JsonValue.Create(Text(value));
        }

        var shape = new JsonObject();
        foreach (var property in value.GetType().GetProperties(BindingFlags.Instance | BindingFlags.Public).Where(property => property.GetIndexParameters().Length == 0))
        {
            try
            {
                shape[property.Name] = Node(property.GetValue(value), depth - 1);
            }
            catch (TargetInvocationException exception)
            {
                shape[property.Name] = $"<threw: {exception.InnerException?.Message}>";
            }
        }

        return shape;
    }

    // A record (it has a clone method) or an anonymous object: values only, by contract.
    private static bool IsData(Type type)
        => type.GetMethod("<Clone>$") is not null
           || (type.IsDefined(typeof(CompilerGeneratedAttribute), inherit: false) && type.Name.Contains("AnonymousType", StringComparison.Ordinal));

    private static string Text(object value)
    {
        try
        {
            return value.ToString() ?? value.GetType().Name;
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            return $"{value.GetType().Name} <ToString threw: {exception.Message}>";
        }
    }
}
