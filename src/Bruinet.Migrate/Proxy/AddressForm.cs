using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Bruinet.Migrate.Proxy;

// How the old app's routes write an address, as data: a pack's proxy/form.json (AD-059). The proxy knows no
// technology's form; it reads this one. An address the form cannot read is refused, never matched as one part.
internal sealed partial record AddressForm(
    string Open,
    string Close,
    string Separator,
    bool KindBeforeName,
    IReadOnlyList<string> Digits,
    IReadOnlyList<string> Rest,
    string? RestMark,
    IReadOnlyList<string> Part,
    bool CaseCounts)
{
    /// <summary>The file a pack gives its form in, under its folder.</summary>
    public const string FileName = "form.json";

    private static readonly TimeSpan MatchTimeout = TimeSpan.FromSeconds(1);

    private static readonly string[] Keys = ["open", "close", "separator", "kindSide", "digits", "rest", "restMark", "part", "caseCounts"];

    /// <summary>No form: an address is matched as it is written, case and all.</summary>
    public static AddressForm Literal { get; } = new(string.Empty, string.Empty, string.Empty, KindBeforeName: false, [], [], null, [], CaseCounts: true);

    private bool IsLiteral => Open.Length == 0;

    /// <summary>The form in a file; a key the reader does not know, or one that is missing, is refused with its name.</summary>
    public static AddressForm Read(string file)
    {
        try
        {
            return Parse(File.ReadAllText(file), file);
        }
        catch (JsonException error)
        {
            throw new AddressFormException($"{file}: not JSON: {error.Message}", error);
        }
    }

    public static AddressForm Parse(string json, string source)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object)
        {
            throw new AddressFormException($"{source}: a form is one JSON object.");
        }

        foreach (var property in root.EnumerateObject())
        {
            if (!Keys.Contains(property.Name, StringComparer.Ordinal))
            {
                throw new AddressFormException($"{source}: the key '{property.Name}' is not one a form has ({string.Join(", ", Keys)}).");
            }
        }

        var side = Text(root, "kindSide", source);
        if (side is not ("before" or "after"))
        {
            throw new AddressFormException($"{source}: kindSide is '{side}'; it is before or after.");
        }

        var form = new AddressForm(
            Text(root, "open", source),
            Text(root, "close", source),
            Text(root, "separator", source),
            side == "before",
            Kinds(root, "digits", source),
            Kinds(root, "rest", source),
            root.TryGetProperty("restMark", out var mark) ? Text(root, "restMark", source) : null,
            Kinds(root, "part", source),
            root.TryGetProperty("caseCounts", out var counts) && counts.ValueKind is JsonValueKind.True or JsonValueKind.False
                ? counts.GetBoolean()
                : throw new AddressFormException($"{source}: caseCounts is missing, or not true or false."));
        var named = form.Digits.Concat(form.Rest).Concat(form.Part).ToList();
        if (named.Distinct(StringComparer.Ordinal).Count() != named.Count)
        {
            throw new AddressFormException($"{source}: a kind is named twice among digits, rest and part.");
        }

        return form;
    }

    /// <summary>The pattern a path is matched with, or null and why the form cannot read the address.</summary>
    public Regex? Pattern(string address, out string? refused)
    {
        refused = null;
        var options = RegexOptions.CultureInvariant | (CaseCounts ? RegexOptions.None : RegexOptions.IgnoreCase);
        if (IsLiteral)
        {
            return new Regex(@"\A" + Regex.Escape(address) + @"\z", options, MatchTimeout);
        }

        var pattern = new StringBuilder(@"\A");
        var at = 0;
        while (at < address.Length)
        {
            var open = address.IndexOf(Open, at, StringComparison.Ordinal);
            var stray = address.IndexOf(Close, at, StringComparison.Ordinal);
            if (stray >= 0 && (open < 0 || stray < open))
            {
                refused = $"the address '{address}' has a {Close} that closes nothing";
                return null;
            }

            if (open < 0)
            {
                pattern.Append(Regex.Escape(address[at..]));
                break;
            }

            var close = address.IndexOf(Close, open + Open.Length, StringComparison.Ordinal);
            if (close < 0)
            {
                refused = $"the address '{address}' has a {Open} that is not closed";
                return null;
            }

            pattern.Append(Regex.Escape(address[at..open]));
            var parameter = address[open..(close + Close.Length)];
            if (Parameter(address[(open + Open.Length)..close], parameter, out refused) is not { } part)
            {
                refused = $"the address '{address}' has {refused}";
                return null;
            }

            pattern.Append(part);
            at = close + Close.Length;
        }

        return new Regex(pattern.Append(@"\z").ToString(), options, MatchTimeout);
    }

    // A parameter's pattern: digits, the rest of the path, or one part of it. A parameter with no kind is one part.
    private string? Parameter(string inner, string written, out string? refused)
    {
        refused = null;
        var rest = false;
        if (RestMark is { Length: > 0 } && inner.StartsWith(RestMark, StringComparison.Ordinal))
        {
            rest = true;
            while (inner.StartsWith(RestMark, StringComparison.Ordinal))
            {
                inner = inner[RestMark.Length..];
            }
        }

        string name;
        string? kind = null;
        var cut = inner.IndexOf(Separator, StringComparison.Ordinal);
        if (cut < 0)
        {
            name = inner;
        }
        else
        {
            var (first, second) = (inner[..cut], inner[(cut + Separator.Length)..]);
            (kind, name) = KindBeforeName ? (first, second) : (second, first);
        }

        if (!PlainName().IsMatch(name))
        {
            // An optional or default value, a constraint, or no name at all.
            refused = $"the parameter {written}, whose name '{name}' is not a plain name";
            return null;
        }

        if (rest)
        {
            if (kind is not null)
            {
                refused = $"the parameter {written}, which takes the rest of the path and has a kind too";
                return null;
            }

            return ".+";
        }

        if (kind is null || Part.Contains(kind, StringComparer.Ordinal))
        {
            return "[^/]+";
        }

        if (Digits.Contains(kind, StringComparer.Ordinal))
        {
            return @"\d+";
        }

        if (Rest.Contains(kind, StringComparer.Ordinal))
        {
            return ".+";
        }

        refused = $"the parameter {written}, whose kind '{kind}' the form does not name";
        return null;
    }

    private static string Text(JsonElement root, string key, string source)
        => root.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.String && value.GetString() is { Length: > 0 } text
            ? text
            : throw new AddressFormException($"{source}: {key} is missing, or not a string with something in it.");

    private static List<string> Kinds(JsonElement root, string key, string source)
    {
        if (!root.TryGetProperty(key, out var value))
        {
            return [];
        }

        if (value.ValueKind != JsonValueKind.Array || value.EnumerateArray().Any(item => item.ValueKind != JsonValueKind.String || item.GetString() is not { Length: > 0 }))
        {
            throw new AddressFormException($"{source}: {key} is a list of kinds, each a string with something in it.");
        }

        return [.. value.EnumerateArray().Select(item => item.GetString()!)];
    }

    [GeneratedRegex(@"\A[A-Za-z_][A-Za-z0-9_]*\z", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex PlainName();
}

/// <summary>A form of address that cannot be read.</summary>
internal sealed class AddressFormException : Exception
{
    public AddressFormException(string message)
        : base(message)
    {
    }

    public AddressFormException(string message, Exception inner)
        : base(message, inner)
    {
    }

    public AddressFormException()
    {
    }
}
