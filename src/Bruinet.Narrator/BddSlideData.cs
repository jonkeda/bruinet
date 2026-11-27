using System.Text.Json;

namespace Bruinet.Narrator;

/// <summary>
/// What a slide's <c>Data</c> file holds, written by a test during the run and read when the video
/// is made. Every part is optional: <c>title</c>, <c>subtitle</c> and <c>note</c> replace the slide's;
/// <c>columns</c> and <c>rows</c> fill a Table slide; <c>numbers</c> fill a Numbers slide.
/// </summary>
/// <param name="Title">Replaces the slide's title.</param>
/// <param name="Subtitle">Replaces the slide's subtitle.</param>
/// <param name="Note">Replaces the slide's caption.</param>
/// <param name="Columns">A table's header.</param>
/// <param name="Rows">A table's rows, each a list of cells.</param>
/// <param name="Numbers">The numbers, each a label and a value.</param>
public sealed record BddSlideData(
    string? Title = null,
    string? Subtitle = null,
    string? Note = null,
    IReadOnlyList<string>? Columns = null,
    IReadOnlyList<IReadOnlyList<string>>? Rows = null,
    IReadOnlyList<BddSlideNumber>? Numbers = null)
{
    /// <summary>Reads a Data file.</summary>
    /// <param name="path">The file.</param>
    public static BddSlideData Load(string path)
    {
        using var document = JsonDocument.Parse(File.ReadAllText(path), new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object)
        {
            throw new InvalidDataException($"{path} is not a slide's data: it holds an object with columns and rows, or numbers.");
        }

        return new BddSlideData(
            Text(root, "title"),
            Text(root, "subtitle"),
            Text(root, "note"),
            Property(root, "columns") is { ValueKind: JsonValueKind.Array } columns ? [.. columns.EnumerateArray().Select(Cell)] : null,
            Property(root, "rows") is { ValueKind: JsonValueKind.Array } rows ? [.. rows.EnumerateArray().Select(row => (IReadOnlyList<string>)[.. row.ValueKind == JsonValueKind.Array ? row.EnumerateArray().Select(Cell) : [Cell(row)]])] : null,
            Property(root, "numbers") is { ValueKind: JsonValueKind.Array } numbers ? [.. numbers.EnumerateArray().Select(number => new BddSlideNumber(Text(number, "label") ?? string.Empty, Text(number, "value") ?? string.Empty))] : null);
    }

    /// <summary>
    /// Where a slide's Data file is: its path with environment variables expanded; a full path as it
    /// is, else the first that exists of the current folder, the script's folder and each folder above
    /// it. Null when none exists.
    /// </summary>
    /// <param name="data">The slide's <c>Data</c> value.</param>
    /// <param name="baseFolder">The folder of the script or reel.</param>
    public static string? Resolve(string data, string baseFolder)
    {
        ArgumentNullException.ThrowIfNull(data);
        var path = Environment.ExpandEnvironmentVariables(data);
        if (Path.IsPathRooted(path))
        {
            return File.Exists(path) ? Path.GetFullPath(path) : null;
        }

        var current = Path.GetFullPath(path);
        if (File.Exists(current))
        {
            return current;
        }

        for (var folder = new DirectoryInfo(Path.GetFullPath(baseFolder)); folder is not null; folder = folder.Parent)
        {
            var candidate = Path.Combine(folder.FullName, path);
            if (File.Exists(candidate))
            {
                return Path.GetFullPath(candidate);
            }
        }

        return null;
    }

    private static JsonElement? Property(JsonElement element, string name)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        foreach (var property in element.EnumerateObject())
        {
            if (property.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
            {
                return property.Value;
            }
        }

        return null;
    }

    private static string? Text(JsonElement element, string name)
        => Property(element, name) is { } value && value.ValueKind is not (JsonValueKind.Null or JsonValueKind.Undefined) ? Cell(value) : null;

    // A cell may be a string, a number or a boolean; it shows as written.
    private static string Cell(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.String => value.GetString() ?? string.Empty,
        JsonValueKind.Null => string.Empty,
        _ => value.GetRawText(),
    };
}
