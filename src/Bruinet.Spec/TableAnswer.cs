using System.Text.RegularExpressions;

namespace Bruinet.Spec;

/// <summary>
/// The words a cell of a typed table (<c>docs/spec/table-formats.md</c>) says an app's answer in: a message in
/// quotes, <c>Accepted</c>, or a status number.
/// </summary>
public static partial class TableAnswer
{
    /// <summary>The app took what was sent.</summary>
    public const string Accepted = "Accepted";

    /// <summary>The app showed the form again and said nothing the messages list knows.</summary>
    public const string ShownAgain = "Shown again";

    /// <summary>A holder cell that names nothing: nobody holds the cell.</summary>
    public const string None = "none";

    /// <summary>Whether a cell is a message: text between double quotes.</summary>
    /// <param name="cell">The cell's text.</param>
    public static bool IsMessage(string cell)
    {
        ArgumentNullException.ThrowIfNull(cell);
        var text = cell.Trim();
        return text.Length > 2 && text[0] == '"' && text[^1] == '"';
    }

    /// <summary>The words of a message cell, without its quotes; the cell as it is when it is no message.</summary>
    /// <param name="cell">The cell's text.</param>
    public static string Message(string cell) => IsMessage(cell) ? cell.Trim()[1..^1] : cell.Trim();

    /// <summary>Whether a cell is a status number, such as <c>400</c>.</summary>
    /// <param name="cell">The cell's text.</param>
    public static bool IsStatus(string cell)
    {
        ArgumentNullException.ThrowIfNull(cell);
        return Status().IsMatch(cell.Trim());
    }

    /// <summary>Whether a cell is an answer in the words of the format.</summary>
    /// <param name="cell">The cell's text.</param>
    public static bool IsAnswer(string cell) =>
        IsMessage(cell) || IsStatus(cell) || Is(cell, Accepted) || Is(cell, ShownAgain);

    /// <summary>Whether a holder cell names nothing: <c>none</c>, with or without emphasis and a reason.</summary>
    /// <param name="cell">The cell's text.</param>
    public static bool IsNone(string cell)
    {
        ArgumentNullException.ThrowIfNull(cell);
        var text = cell.Replace("*", string.Empty, StringComparison.Ordinal).Trim();
        return text.Length == 0 || NoneWord().IsMatch(text);
    }

    /// <summary>
    /// Whether an app's answer is the one a cell expects. A message's <c>{name}</c>, or <c>{?}</c>, stands for any text, so
    /// <c>"User {name} is already registered."</c> is the same as <c>"User test is already registered."</c>.
    /// </summary>
    /// <param name="expected">The cell's text.</param>
    /// <param name="actual">The app's answer, in the same words.</param>
    public static bool Same(string expected, string actual)
    {
        ArgumentNullException.ThrowIfNull(expected);
        ArgumentNullException.ThrowIfNull(actual);
        if (IsMessage(expected) && IsMessage(actual))
            return Pattern(Message(expected)).IsMatch(Message(actual));
        return string.Equals(expected.Trim(), actual.Trim(), StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>A message as a pattern for a whole text: each <c>{name}</c> is any text, the rest is itself.</summary>
    /// <param name="message">The message's words, without quotes.</param>
    public static Regex Pattern(string message) => new("^" + Inner(message) + "$", RegexOptions.CultureInvariant);

    /// <summary>Finds a message in a page's text; null when it is not there. The first find is given.</summary>
    /// <param name="message">The message's words, without quotes.</param>
    /// <param name="pageText">The text of a page.</param>
    public static string? Find(string message, string pageText)
    {
        ArgumentNullException.ThrowIfNull(pageText);
        var match = new Regex(Inner(message), RegexOptions.CultureInvariant).Match(pageText);
        return match.Success ? match.Value : null;
    }

    private static string Inner(string message)
    {
        ArgumentNullException.ThrowIfNull(message);
        return string.Concat(Placeholder().Split(message).Select((part, index) => index % 2 == 0 ? Regex.Escape(part) : @"[^\r\n]+?"));
    }

    private static bool Is(string cell, string word) => string.Equals(cell.Trim(), word, StringComparison.OrdinalIgnoreCase);

    [GeneratedRegex(@"^\d{3}$")]
    private static partial Regex Status();

    [GeneratedRegex(@"^none\b", RegexOptions.IgnoreCase)]
    private static partial Regex NoneWord();

    // Split keeps the captured names at the odd places.
    [GeneratedRegex(@"\{(\w+|\?)\}")]
    private static partial Regex Placeholder();
}
