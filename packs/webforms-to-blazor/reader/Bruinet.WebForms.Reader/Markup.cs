using System.Text.RegularExpressions;

namespace Bruinet.WebForms.Reader;

/// <summary>
/// One markup file of Web Forms (<c>.aspx</c>, <c>.Master</c>, <c>.ascx</c>, <c>.asax</c>, <c>.ashx</c>, <c>.asmx</c>),
/// read for what a migration needs: its directive, the controls it registers and places, the addresses and route
/// names it names, and its code expressions. Comments are left out; lines count from 1.
/// </summary>
internal sealed partial class Markup
{
    /// <summary>Attributes whose value is an address.</summary>
    private static readonly HashSet<string> AddressAttributes = new(StringComparer.OrdinalIgnoreCase)
    {
        "href", "src", "action", "poster", "data-src", "ImageUrl", "NavigateUrl", "PostBackUrl", "BackImageUrl", "Path", "DebugPath",
    };

    private readonly string _text;

    private Markup(string text) => _text = text;

    /// <summary>The directive's name: Page, Master, Control, Application, WebHandler, WebService; null when it has none.</summary>
    public string? Directive { get; private set; }

    /// <summary>The directive's attributes; names ignore case, as ASP.NET's do.</summary>
    public Dictionary<string, string> Attributes { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary><c>&lt;%@ Register Src="~/X.ascx" TagPrefix="p" TagName="n" %&gt;</c>, and those that name a namespace.</summary>
    public List<Dictionary<string, string>> Registers { get; } = [];

    /// <summary>Every tag with <c>runat="server"</c> or a prefix, with its attributes and line.</summary>
    public List<Tag> ServerTags { get; } = [];

    /// <summary>Addresses written as they are: an attribute's value or a <c>~/</c> path in an expression.</summary>
    public List<(string Value, int Line)> Addresses { get; } = [];

    /// <summary>Addresses with an expression in them, such as <c>/Pics/&lt;%#:Item.PictureFileName%&gt;</c>.</summary>
    public List<(string Value, int Line)> DynamicAddresses { get; } = [];

    /// <summary>Route names: <c>&lt;%$RouteUrl:RouteName=X%&gt;</c> and <c>GetRouteUrl("X", …)</c>.</summary>
    public List<(string Value, int Line)> RouteNames { get; } = [];

    /// <summary>Data-binding (<c>&lt;%#</c>), encoded (<c>&lt;%:</c>) and plain (<c>&lt;%=</c>) expressions.</summary>
    public List<(string Kind, string Text, int Line)> Expressions { get; } = [];

    public static Markup Read(string text)
    {
        var markup = new Markup(WithoutComments(text));
        markup.ReadDirectives();
        markup.ReadTags();
        markup.ReadExpressions();
        return markup;
    }

    public int LineAt(int index)
    {
        var line = 1;
        for (var i = 0; i < index && i < _text.Length; i++)
        {
            if (_text[i] == '\n')
            {
                line++;
            }
        }

        return line;
    }

    /// <summary>Comments, server-side and HTML, become blanks with their line breaks kept.</summary>
    private static string WithoutComments(string text)
    {
        static string Blank(Match match) => new([.. match.Value.Select(character => character == '\n' ? '\n' : ' ')]);
        return HtmlComment().Replace(ServerComment().Replace(text, Blank), Blank);
    }

    private void ReadDirectives()
    {
        foreach (Match match in DirectiveRegex().Matches(_text))
        {
            var name = match.Groups[1].Value;
            var attributes = ReadAttributes(match.Groups[2].Value);
            if (name.Equals("Register", StringComparison.OrdinalIgnoreCase))
            {
                Registers.Add(attributes);
            }
            else if (Directive is null && !name.Equals("Import", StringComparison.OrdinalIgnoreCase) && !name.Equals("Assembly", StringComparison.OrdinalIgnoreCase)
                && !name.Equals("Reference", StringComparison.OrdinalIgnoreCase) && !name.Equals("OutputCache", StringComparison.OrdinalIgnoreCase)
                && !name.Equals("MasterType", StringComparison.OrdinalIgnoreCase) && !name.Equals("PreviousPageType", StringComparison.OrdinalIgnoreCase)
                && !name.Equals("Implements", StringComparison.OrdinalIgnoreCase))
            {
                Directive = char.ToUpperInvariant(name[0]) + name[1..];
                foreach (var (key, value) in attributes)
                {
                    Attributes[key] = value;
                }
            }
        }
    }

    private void ReadTags()
    {
        var prefixes = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "asp", "webopt" };
        foreach (var register in Registers)
        {
            if (register.TryGetValue("TagPrefix", out var prefix))
            {
                prefixes.Add(prefix);
            }
        }

        foreach (Match match in TagRegex().Matches(_text))
        {
            var name = match.Groups[1].Value;
            var attributes = ReadAttributes(match.Groups[2].Value);
            var line = LineAt(match.Index);
            var colon = name.IndexOf(':', StringComparison.Ordinal);
            var server = (colon > 0 && prefixes.Contains(name[..colon]))
                || (attributes.TryGetValue("runat", out var runat) && runat.Equals("server", StringComparison.OrdinalIgnoreCase));
            if (server)
            {
                ServerTags.Add(new Tag(name, attributes, line));
            }

            foreach (var (key, value) in attributes)
            {
                if (!AddressAttributes.Contains(key))
                {
                    continue;
                }

                var expression = value.IndexOf("<%", StringComparison.Ordinal);
                if (expression < 0)
                {
                    Addresses.Add((value, line));
                }
                else if (expression > 0 && (value[0] == '/' || value.StartsWith("~/", StringComparison.Ordinal)))
                {
                    DynamicAddresses.Add((value, line));
                }
            }
        }
    }

    private void ReadExpressions()
    {
        foreach (Match match in ExpressionRegex().Matches(_text))
        {
            var kind = match.Groups[1].Value;
            var text = match.Groups[2].Value.Trim();
            var line = LineAt(match.Index);
            if (kind == "$")
            {
                if (RouteNameRegex().Match(text) is { Success: true } route)
                {
                    RouteNames.Add((route.Groups[1].Value, line));
                }

                continue;
            }

            Expressions.Add((kind, text, line));
            foreach (Match call in GetRouteUrlRegex().Matches(text))
            {
                RouteNames.Add((call.Groups[1].Value, line));
            }

            foreach (Match path in AppPathRegex().Matches(text))
            {
                Addresses.Add((path.Groups[1].Value, line));
            }
        }
    }

    private static Dictionary<string, string> ReadAttributes(string text)
    {
        var attributes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (Match match in AttributeRegex().Matches(text))
        {
            attributes[match.Groups[1].Value] = match.Groups[3].Success ? match.Groups[3].Value : match.Groups[4].Value;
        }

        return attributes;
    }

    [GeneratedRegex(@"<%--.*?--%>", RegexOptions.Singleline)]
    private static partial Regex ServerComment();

    [GeneratedRegex(@"<!--.*?-->", RegexOptions.Singleline)]
    private static partial Regex HtmlComment();

    [GeneratedRegex(@"<%@\s*(\w+)(.*?)%>", RegexOptions.Singleline)]
    private static partial Regex DirectiveRegex();

    // A tag and its attributes; a value in quotes may hold '>' and '<%...%>'.
    [GeneratedRegex(@"<([A-Za-z][\w:.-]*)((?:\s+[\w:.-]+(?:\s*=\s*(?:""[^""]*""|'[^']*'|[^\s>""']+))?)*)\s*/?>", RegexOptions.Singleline)]
    private static partial Regex TagRegex();

    [GeneratedRegex(@"([\w:.-]+)\s*=\s*(""([^""]*)""|'([^']*)')", RegexOptions.Singleline)]
    private static partial Regex AttributeRegex();

    [GeneratedRegex(@"<%([#:=$])(.*?)%>", RegexOptions.Singleline)]
    private static partial Regex ExpressionRegex();

    [GeneratedRegex(@"RouteUrl\s*:\s*RouteName\s*=\s*([\w.-]+)", RegexOptions.IgnoreCase)]
    private static partial Regex RouteNameRegex();

    [GeneratedRegex(@"GetRouteUrl\s*\(\s*""([^""]+)""")]
    private static partial Regex GetRouteUrlRegex();

    [GeneratedRegex(@"""(~/[^""]*)""")]
    private static partial Regex AppPathRegex();
}

/// <summary>A tag of the markup: <c>asp:TextBox</c>, or an HTML tag with <c>runat="server"</c>.</summary>
internal sealed record Tag(string Name, Dictionary<string, string> Attributes, int Line)
{
    public string? Id => Attributes.TryGetValue("ID", out var id) ? id : null;

    /// <summary>The tag and its ID, as a migration names it: <c>asp:TextBox#Name</c>.</summary>
    public string Label => Id is null ? Name : $"{Name}#{Id}";
}
