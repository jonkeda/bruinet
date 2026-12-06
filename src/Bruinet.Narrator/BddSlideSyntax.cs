using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace Bruinet.Narrator;

/// <summary>
/// A line of code coloured by its file's extension, for a <c>File</c> slide: keywords, strings, comments and the tags
/// of markup each get a class. A few rules a language, not a parser: a line is coloured on its own, so a comment or a
/// string that spans lines is coloured on its first line only.
/// </summary>
internal static partial class BddSlideSyntax
{
    private static readonly HashSet<string> CLike = new(StringComparer.Ordinal)
    {
        "abstract", "async", "await", "bool", "break", "case", "catch", "class", "const", "continue", "default", "do", "double",
        "else", "enum", "export", "false", "finally", "for", "foreach", "function", "if", "import", "in", "int", "interface",
        "internal", "is", "let", "namespace", "new", "null", "override", "private", "protected", "public", "readonly", "record",
        "return", "sealed", "static", "string", "struct", "switch", "this", "throw", "true", "try", "using", "var", "void",
        "while", "yield", "init", "get", "set",
    };

    private static readonly HashSet<string> Python = new(StringComparer.Ordinal)
    {
        "and", "as", "assert", "async", "await", "break", "class", "continue", "def", "elif", "else", "except", "False", "finally",
        "for", "from", "if", "import", "in", "is", "lambda", "None", "not", "or", "pass", "raise", "return", "True", "try", "while",
        "with", "yield",
    };

    private static readonly HashSet<string> Gherkin = new(StringComparer.Ordinal)
    {
        "Given", "When", "Then", "And", "But", "Scenario:", "Feature:", "Background", "Examples:", "Rule:",
    };

    /// <summary>The kind of colouring a file gets by its name; null when it gets none.</summary>
    /// <param name="file">The file's name or path.</param>
    public static string? Kind(string? file)
    {
        var name = Path.GetFileName(file ?? string.Empty).ToLowerInvariant();
        return name switch
        {
            _ when name.EndsWith(".feature.md", StringComparison.Ordinal) || name.EndsWith(".feature", StringComparison.Ordinal) => "gherkin",
            _ when name.EndsWith(".razor", StringComparison.Ordinal) || name.EndsWith(".cshtml", StringComparison.Ordinal) || name.EndsWith(".aspx", StringComparison.Ordinal)
                || name.EndsWith(".ascx", StringComparison.Ordinal) || name.EndsWith(".master", StringComparison.Ordinal) || name.EndsWith(".html", StringComparison.Ordinal)
                || name.EndsWith(".xml", StringComparison.Ordinal) || name.EndsWith(".csproj", StringComparison.Ordinal) || name.EndsWith(".config", StringComparison.Ordinal) => "markup",
            _ when name.EndsWith(".cs", StringComparison.Ordinal) || name.EndsWith(".js", StringComparison.Ordinal) || name.EndsWith(".ts", StringComparison.Ordinal)
                || name.EndsWith(".java", StringComparison.Ordinal) || name.EndsWith(".rs", StringComparison.Ordinal) => "code",
            _ when name.EndsWith(".py", StringComparison.Ordinal) => "python",
            _ when name.EndsWith(".md", StringComparison.Ordinal) => "markdown",
            _ => null,
        };
    }

    /// <summary>A line as HTML: encoded, with its parts in spans of the classes <c>k</c>, <c>s</c>, <c>c</c> and <c>t</c>.</summary>
    /// <param name="text">The line.</param>
    /// <param name="kind">What <see cref="Kind"/> gave for its file; null for plain text.</param>
    public static string Colour(string text, string? kind)
    {
        ArgumentNullException.ThrowIfNull(text);
        return kind switch
        {
            "code" => Tokens(text, CodeToken(), CLike),
            "python" => Tokens(text, PythonToken(), Python),
            "gherkin" => Tokens(text, GherkinToken(), Gherkin),
            "markup" => Tokens(text, MarkupToken(), CLike),
            "markdown" => MarkdownHeading().IsMatch(text) ? Span("k", text) : Tokens(text, MarkdownToken(), []),
            _ => Encode(text),
        };
    }

    // Each match is a comment, a string, a tag or a word; what lies between is plain.
    private static string Tokens(string text, Regex tokens, HashSet<string> keywords)
    {
        var html = new StringBuilder();
        var at = 0;
        foreach (Match match in tokens.Matches(text))
        {
            html.Append(Encode(text[at..match.Index]));
            var part = match.Value;
            html.Append(match.Groups["c"].Success ? Span("c", part)
                : match.Groups["s"].Success ? Span("s", part)
                : match.Groups["t"].Success ? Span("t", part)
                : keywords.Contains(part) ? Span("k", part)
                : Encode(part));
            at = match.Index + match.Length;
        }

        return html.Append(Encode(text[at..])).ToString();
    }

    private static string Span(string kind, string text) => $"<span class=\"{kind}\">{Encode(text)}</span>";

    private static string Encode(string text) => WebUtility.HtmlEncode(text);

    [GeneratedRegex("""(?<c>//.*$|/\*.*?(\*/|$))|(?<s>@?"(\\.|[^"\\])*"?|'(\\.|[^'\\])*'?)|(?<t>\[[A-Z]\w*)|\b\w+\b""")]
    private static partial Regex CodeToken();

    [GeneratedRegex("""(?<c>#.*$)|(?<s>"(\\.|[^"\\])*"?|'(\\.|[^'\\])*'?)|\b\w+\b""")]
    private static partial Regex PythonToken();

    [GeneratedRegex("""(?<s>"[^"]*"?)|(?<t>^\s*\#{1,6}\s.*$|^\s*```\w*)|\b\w+:?""")]
    private static partial Regex GherkinToken();

    [GeneratedRegex("""(?<c><!--.*?(-->|$)|<%--.*?(--%>|$)|@\*.*?(\*@|$))|(?<s>"[^"]*"?)|(?<t></?[\w:.-]+|/?>|<%[@#=:]?|%>|@\w+)|\b\w+\b""")]
    private static partial Regex MarkupToken();

    [GeneratedRegex("""(?<s>`[^`]*`?)|(?<t>^\s*([-*]|\d+\.)\s)""")]
    private static partial Regex MarkdownToken();

    [GeneratedRegex("""^\s*#{1,6}\s""")]
    private static partial Regex MarkdownHeading();
}
