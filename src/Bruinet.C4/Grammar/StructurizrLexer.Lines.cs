using Antlr4.Runtime;

namespace Bruinet.C4.Grammar;

// What the Structurizr lexer knows of the line it is in: whether anything was read on it yet, which word heads it
// (and so may be a keyword), and whether it opens an inline script. Upstream reads a line's first token, after an
// optional `identifier =`, as its keyword and every other token as a string; the head word is given its
// keyword's token type here, and an arrow after it its arrow type.
internal partial class StructurizrLexer
{
    // The DSL word of a keyword token, as it is written in the language reference; null for other tokens.
    internal static string? KeywordText(int type) => Heads.FirstOrDefault(h => h.Value == type).Key;

    private static readonly Dictionary<string, int> Heads = new(StringComparer.OrdinalIgnoreCase)
    {
        ["workspace"] = K_WORKSPACE,
        ["name"] = K_NAME,
        ["description"] = K_DESCRIPTION,
        ["properties"] = K_PROPERTIES,
        ["model"] = K_MODEL,
        ["views"] = K_VIEWS,
        ["configuration"] = K_CONFIGURATION,
        ["archetypes"] = K_ARCHETYPES,
        ["person"] = K_PERSON,
        ["softwareSystem"] = K_SOFTWARE_SYSTEM,
        ["container"] = K_CONTAINER,
        ["component"] = K_COMPONENT,
        ["element"] = K_ELEMENT,
        ["group"] = K_GROUP,
        ["enterprise"] = K_ENTERPRISE,
        ["deploymentEnvironment"] = K_DEPLOYMENT_ENVIRONMENT,
        ["deploymentGroup"] = K_DEPLOYMENT_GROUP,
        ["deploymentNode"] = K_DEPLOYMENT_NODE,
        ["infrastructureNode"] = K_INFRASTRUCTURE_NODE,
        ["softwareSystemInstance"] = K_SOFTWARE_SYSTEM_INSTANCE,
        ["containerInstance"] = K_CONTAINER_INSTANCE,
        ["instanceOf"] = K_INSTANCE_OF,
        ["healthCheck"] = K_HEALTH_CHECK,
        ["technology"] = K_TECHNOLOGY,
        ["instances"] = K_INSTANCES,
        ["tags"] = K_TAGS,
        ["tag"] = K_TAG,
        ["url"] = K_URL,
        ["perspectives"] = K_PERSPECTIVES,
        ["metadata"] = K_METADATA,
        ["systemLandscape"] = K_SYSTEM_LANDSCAPE,
        ["systemContext"] = K_SYSTEM_CONTEXT,
        ["dynamic"] = K_DYNAMIC,
        ["deployment"] = K_DEPLOYMENT,
        ["filtered"] = K_FILTERED,
        ["image"] = K_IMAGE,
        ["custom"] = K_CUSTOM,
        ["include"] = K_INCLUDE,
        ["exclude"] = K_EXCLUDE,
        ["animation"] = K_ANIMATION,
        ["animationStep"] = K_ANIMATION_STEP,
        ["autoLayout"] = K_AUTOLAYOUT,
        ["default"] = K_DEFAULT,
        ["title"] = K_TITLE,
        ["styles"] = K_STYLES,
        ["light"] = K_LIGHT,
        ["dark"] = K_DARK,
        ["relationship"] = K_RELATIONSHIP,
        ["theme"] = K_THEME,
        ["themes"] = K_THEMES,
        ["terminology"] = K_TERMINOLOGY,
        ["plantuml"] = K_PLANTUML,
        ["mermaid"] = K_MERMAID,
        ["kroki"] = K_KROKI,
        ["scope"] = K_SCOPE,
        ["visibility"] = K_VISIBILITY,
        ["users"] = K_USERS,
        ["!include"] = D_INCLUDE,
        ["!docs"] = D_DOCS,
        ["!adrs"] = D_ADRS,
        ["!decisions"] = D_DECISIONS,
        ["!constant"] = D_CONSTANT,
        ["!const"] = D_CONST,
        ["!var"] = D_VAR,
        ["!identifiers"] = D_IDENTIFIERS,
        ["!impliedRelationships"] = D_IMPLIED_RELATIONSHIPS,
        ["impliedRelationships"] = D_IMPLIED_RELATIONSHIPS,
        ["!ref"] = D_REF,
        ["!extend"] = D_EXTEND,
        ["!element"] = D_ELEMENT,
        ["!elements"] = D_ELEMENTS,
        ["!relationship"] = D_RELATIONSHIP,
        ["!relationships"] = D_RELATIONSHIPS,
        ["!plugin"] = D_PLUGIN,
        ["!script"] = D_SCRIPT,
        ["!components"] = D_COMPONENTS,
    };

    // The inline script languages: a `!script` line naming one opens a script body.
    private static readonly HashSet<string> ScriptLanguages = new(StringComparer.OrdinalIgnoreCase)
    {
        "javascript", "groovy", "kotlin", "ruby", "csharp",
    };

    private readonly List<IToken> line = [];
    private bool scriptNext;

    // Nothing but whitespace was read on this line so far.
    private bool AtLineStart => line.Count == 0;

    // The next character ends the line.
    private bool AtEndOfLine => InputStream.LA(1) is '\n' or '\r';

    // The rest of the line is whitespace.
    private bool AtLineEnd
    {
        get
        {
            for (var i = 1; ; i++)
            {
                var c = InputStream.LA(i);
                if (c is '\n' or '\r' or IntStreamConstants.EOF)
                {
                    return true;
                }

                if (c is not (' ' or '\t'))
                {
                    return false;
                }
            }
        }
    }

    public override IToken NextToken()
    {
        var token = base.NextToken();
        if (token.Type == NL || token.Type == Eof)
        {
            if (scriptNext && token.Type == NL)
            {
                PushMode(SCRIPT);
            }

            scriptNext = false;
            line.Clear();
            return token;
        }

        if (token is CommonToken common && CurrentMode == DefaultModeIndex)
        {
            common.Type = Retype(common);
        }

        // The line that ends an inline script is } with whitespace around it.
        if (token.Type == RBRACE && token is CommonToken brace && brace.Text != "}")
        {
            brace.Text = "}";
        }

        line.Add(token);
        if (token.Type == LBRACE && line.Count >= 3 && line[0].Type == D_SCRIPT && ScriptLanguages.Contains(line[1].Text))
        {
            scriptNext = true;
        }

        return token;
    }

    private const int DefaultModeIndex = 0;

    private int Retype(CommonToken token)
    {
        if (token.Type != WORD)
        {
            return token.Type;
        }

        // The head: the first token, or the first after "identifier =".
        var head = line.Count == 0 || (line.Count == 2 && line[1].Type == ASSIGN);
        // An arrow: the head (an archetype "x = ->"), the second token ("a -> b"), the second after "r =", or the second
        // after a dynamic view's order ("2: a -> b").
        var second = line.Count == 1 || (line.Count == 3 && line[1].Type == ASSIGN) || (line.Count == 2 && line[0].Text.EndsWith(':'));
        if (IsArrow(token.Text) && (head || second))
        {
            return token.Text == "-/>" ? NO_ARROW : ARROW;
        }

        return head && Heads.TryGetValue(token.Text, out var keyword) ? keyword : WORD;
    }

    // `->`, `-/>`, or a relationship archetype's `--name->`.
    private static bool IsArrow(string text) =>
        text is "->" or "-/>" || (text.Length > 4 && text.StartsWith("--", StringComparison.Ordinal) && text.EndsWith("->", StringComparison.Ordinal));
}
