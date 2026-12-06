using System.Text;

namespace Bruinet.Migrate;

// The text of a file of code without its comments, so that a mark of it stays when only comments change (AD-061).
// The form of a comment is known by the file's extension: C# and Rust, T-SQL, MSBuild's XML, Razor. Any other file,
// and one that cannot be read with certainty (a string that does not end, a form this does not read), gives null: its
// bytes are its mark. A doc comment is code: a compiler reads it (Rust's doc tests, C#'s XML docs).
internal static class CodeText
{
    // Where a comment was: never in a text that is read, which then gives null.
    private const char Gone = '\u0001';

    private enum Form
    {
        CSharp,
        Rust,
        Sql,
        Xml,
        Razor,
    }

    private static readonly Dictionary<string, Form> Forms = new(StringComparer.OrdinalIgnoreCase)
    {
        [".cs"] = Form.CSharp,
        [".rs"] = Form.Rust,
        [".sql"] = Form.Sql,
        [".csproj"] = Form.Xml,
        [".props"] = Form.Xml,
        [".targets"] = Form.Xml,
        [".slnx"] = Form.Xml,
        [".razor"] = Form.Razor,
        [".cshtml"] = Form.Razor,
    };

    // The extensions whose comments are left out of a mark.
    public static IReadOnlyCollection<string> Extensions => Forms.Keys;

    // The text without its comments, or null when the file's form is not known or the text cannot be read with
    // certainty. Line ends are taken as `\n`.
    public static string? WithoutComments(string extension, string text)
    {
        if (!Forms.TryGetValue(extension, out var form) || text.Contains(Gone, StringComparison.Ordinal))
        {
            return null;
        }

        text = text.Replace("\r\n", "\n", StringComparison.Ordinal);
        var marked = form switch
        {
            Form.CSharp => new CLike(text, rust: false).Read(),
            Form.Rust => new CLike(text, rust: true).Read(),
            Form.Sql => Sql(text),
            Form.Xml => Xml(text),
            _ => Razor(text),
        };
        return marked is null ? null : form switch
        {
            // In a language of tokens the space around a comment is no code: a comment that was a line leaves no
            // line, one at a line's end leaves no space, and one between two tokens leaves one space.
            Form.CSharp or Form.Rust or Form.Sql => Lines(marked, tokens: true),
            // Between MSBuild's elements a line of space is nothing; in a line, only the comment goes.
            Form.Xml => Lines(marked, tokens: false),
            // Razor writes the space around its comment to the page: only the comment goes.
            _ => marked.Replace(Gone.ToString(), string.Empty, StringComparison.Ordinal),
        };
    }

    // The marked text with each comment taken out, line by line.
    private static string Lines(string marked, bool tokens)
    {
        var result = new StringBuilder(marked.Length);
        foreach (var line in marked.Split('\n'))
        {
            if (!line.Contains(Gone, StringComparison.Ordinal))
            {
                result.Append(line).Append('\n');
                continue;
            }

            var kept = tokens ? TokenLine(line) : line.Replace(Gone.ToString(), string.Empty, StringComparison.Ordinal);
            if (kept.Trim(' ', '\t').Length > 0)
            {
                result.Append(kept).Append('\n');
            }
        }

        // The split gave one line more than there were line ends.
        return result.Length > 0 ? result.ToString(0, result.Length - 1) : string.Empty;
    }

    // A line of tokens without its comments: a comment and the space around it are one space between two tokens,
    // nothing at the line's end, and the indent alone at its start.
    private static string TokenLine(string line)
    {
        var result = new StringBuilder(line.Length);
        var index = 0;
        while (index < line.Length)
        {
            var start = index;
            while (start < line.Length && line[start] is ' ' or '\t')
            {
                start++;
            }

            if (start < line.Length && line[start] == Gone)
            {
                var end = start;
                while (end < line.Length && line[end] is ' ' or '\t' or Gone)
                {
                    end++;
                }

                if (result.Length == 0)
                {
                    // At the line's start the indent stays: a line that is only a comment is dropped whole.
                    result.Append(line, index, start - index);
                }
                else if (end < line.Length)
                {
                    result.Append(' ');
                }

                index = end;
                continue;
            }

            result.Append(line, index, start - index);
            if (start < line.Length)
            {
                result.Append(line[start]);
            }

            index = start + 1;
        }

        return result.ToString();
    }

    // T-SQL: `--` to the line's end and `/* */`, which nest; a text between '' and an identifier between "" or [] are
    // read whole. A backslash before a quote or `$$` is another dialect's text: not read.
    private static string? Sql(string text)
    {
        if (text.Contains("\\'", StringComparison.Ordinal) || text.Contains("$$", StringComparison.Ordinal))
        {
            return null;
        }

        var result = new StringBuilder(text.Length);
        var index = 0;
        while (index < text.Length)
        {
            var c = text[index];
            if (c == '-' && At(text, index + 1, '-'))
            {
                index = LineEnd(text, index);
                result.Append(Gone);
            }
            else if (c == '/' && At(text, index + 1, '*'))
            {
                if (BlockEnd(text, index, nests: true) is not { } end)
                {
                    return null;
                }

                index = end;
                result.Append(Gone);
            }
            else if (c is '\'' or '"' or '[')
            {
                var close = c == '[' ? ']' : c;
                var end = index + 1;
                while (true)
                {
                    end = text.IndexOf(close, end);
                    if (end < 0)
                    {
                        return null;
                    }

                    if (At(text, end + 1, close))
                    {
                        end += 2;
                        continue;
                    }

                    break;
                }

                result.Append(text, index, end + 1 - index);
                index = end + 1;
            }
            else
            {
                result.Append(c);
                index++;
            }
        }

        return result.ToString();
    }

    // MSBuild's XML: `<!-- -->`; a CDATA section and a processing instruction are read whole.
    private static string? Xml(string text)
    {
        var result = new StringBuilder(text.Length);
        var index = 0;
        while (index < text.Length)
        {
            if (Starts(text, index, "<!--"))
            {
                var end = text.IndexOf("-->", index + 4, StringComparison.Ordinal);
                if (end < 0)
                {
                    return null;
                }

                index = end + 3;
                result.Append(Gone);
            }
            else if (Starts(text, index, "<![CDATA[") || Starts(text, index, "<?"))
            {
                var close = text[index + 1] == '?' ? "?>" : "]]>";
                var end = text.IndexOf(close, index + 2, StringComparison.Ordinal);
                if (end < 0)
                {
                    return null;
                }

                result.Append(text, index, end + close.Length - index);
                index = end + close.Length;
            }
            else
            {
                result.Append(text[index]);
                index++;
            }
        }

        return result.ToString();
    }

    // Razor: `@* *@`; `@@` is a written @. The C# of its blocks keeps its comments: in a block, markup and code meet,
    // and `//` in markup is text the page shows.
    private static string? Razor(string text)
    {
        var result = new StringBuilder(text.Length);
        var index = 0;
        while (index < text.Length)
        {
            if (Starts(text, index, "@@"))
            {
                result.Append("@@");
                index += 2;
            }
            else if (Starts(text, index, "@*"))
            {
                var end = text.IndexOf("*@", index + 2, StringComparison.Ordinal);
                if (end < 0)
                {
                    return null;
                }

                index = end + 2;
                result.Append(Gone);
            }
            else
            {
                result.Append(text[index]);
                index++;
            }
        }

        return result.ToString();
    }

    private static bool At(string text, int index, char c) => index < text.Length && text[index] == c;

    private static bool Starts(string text, int index, string word) => string.CompareOrdinal(text, index, word, 0, word.Length) == 0;

    // The index of the line end after `index`, or the text's end.
    private static int LineEnd(string text, int index)
    {
        var end = text.IndexOf('\n', index);
        return end < 0 ? text.Length : end;
    }

    // The index after the `*/` that closes the comment at `index`, or null when it does not close.
    private static int? BlockEnd(string text, int index, bool nests)
    {
        var depth = 0;
        for (var at = index; at < text.Length - 1; at++)
        {
            if (text[at] == '/' && text[at + 1] == '*' && (nests || depth == 0))
            {
                depth++;
                at++;
            }
            else if (text[at] == '*' && text[at + 1] == '/')
            {
                depth--;
                at++;
                if (depth == 0)
                {
                    return at + 1;
                }
            }
        }

        return null;
    }

    // C# and Rust: `//` and `/* */`, with Rust's nesting; texts, characters and C#'s directives read whole.
    private sealed class CLike(string text, bool rust)
    {
        private readonly StringBuilder _result = new(text.Length);
        private int _index;

        public string? Read() => Code(inHole: false) ? _result.ToString() : null;

        // Code up to the text's end, or in a hole of an interpolated text up to the `}` that closes it. False when
        // something cannot be read with certainty.
        private bool Code(bool inHole)
        {
            var depth = 0;
            while (_index < text.Length)
            {
                var c = text[_index];
                if (c == '/' && (At(text, _index + 1, '/') || At(text, _index + 1, '*')))
                {
                    if (!Comment())
                    {
                        return false;
                    }
                }
                else if (!rust && c == '#' && LineStartsHere())
                {
                    // A directive's words are its own (`#region Don't`): read whole to the line's end.
                    Copy(LineEnd(text, _index));
                }
                else if (inHole && depth == 0 && c == '}')
                {
                    return true;
                }
                else if (c == ':' && At(text, _index + 1, ':'))
                {
                    Copy(_index + 2);
                }
                else if (inHole && depth == 0 && c == ':')
                {
                    // A format after `:` is text up to the hole's end.
                    var end = text.IndexOf('}', _index);
                    if (end < 0)
                    {
                        return false;
                    }

                    Copy(end);
                    return true;
                }
                else if (c is '"' or '\'' || (rust ? RustPrefix() : CSharpPrefix()) > 0)
                {
                    if (!(rust ? RustLiteral() : CSharpLiteral()))
                    {
                        return false;
                    }
                }
                else
                {
                    depth += c is '(' or '[' or '{' ? 1 : c is ')' or ']' or '}' ? -1 : 0;
                    _result.Append(c);
                    _index++;
                }
            }

            return !inHole;
        }

        // The comment at the index taken out, or a doc comment kept; false when a block does not end.
        private bool Comment()
        {
            var line = text[_index + 1] == '/';
            if ((line ? LineEnd(text, _index) : BlockEnd(text, _index, nests: rust)) is not { } end)
            {
                return false;
            }

            if (Doc(line))
            {
                Copy(end);
            }
            else
            {
                _index = end;
                _result.Append(Gone);
            }

            return true;
        }

        // Whether the comment at the index is a doc comment: C#'s `///` and `/**`, Rust's `///`, `//!`, `/**` and
        // `/*!` (not `////`, `/***` or `/**/`).
        private bool Doc(bool line)
        {
            var third = At(text, _index + 2, '*') || At(text, _index + 2, '/') || At(text, _index + 2, '!') ? text[_index + 2] : '\0';
            if (line)
            {
                return third == '!' ? rust : third == '/' && (!rust || !At(text, _index + 3, '/'));
            }

            return third == '!' ? rust : third == '*' && !At(text, _index + 3, '*') && !At(text, _index + 3, '/');
        }

        private bool LineStartsHere()
        {
            for (var at = _index - 1; at >= 0 && text[at] != '\n'; at--)
            {
                if (text[at] is not (' ' or '\t'))
                {
                    return false;
                }
            }

            return true;
        }

        private void Copy(int end)
        {
            _result.Append(text, _index, end - _index);
            _index = end;
        }

        private bool AfterWord() => _index > 0 && (char.IsLetterOrDigit(text[_index - 1]) || text[_index - 1] == '_');

        // How many `$` and `@` stand before a `"` at the index: a C# text's prefix; 0 when none does.
        private int CSharpPrefix()
        {
            var at = _index;
            while (at < text.Length && text[at] is '$' or '@')
            {
                at++;
            }

            return at > _index && At(text, at, '"') ? at - _index : 0;
        }

        private bool CSharpLiteral()
        {
            if (text[_index] == '\'')
            {
                return Character();
            }

            var prefix = CSharpPrefix();
            var dollars = text.AsSpan(_index, prefix).Count('$');
            var verbatim = text.AsSpan(_index, prefix).Contains('@');
            var start = _index;
            _index += prefix;
            var quotes = 0;
            while (At(text, _index + quotes, '"'))
            {
                quotes++;
            }

            if (!verbatim && quotes >= 3)
            {
                // A raw text ends at as many quotes as it began with. One with holes is not read.
                if (dollars > 0)
                {
                    return false;
                }

                var end = text.IndexOf(new string('"', quotes), _index + quotes, StringComparison.Ordinal);
                if (end < 0)
                {
                    return false;
                }

                _index = start;
                Copy(end + quotes);
                return true;
            }

            _result.Append(text, start, _index + 1 - start);
            _index++;
            while (_index < text.Length)
            {
                var c = text[_index];
                if (verbatim && c == '"' && At(text, _index + 1, '"'))
                {
                    Copy(_index + 2);
                }
                else if (c == '"')
                {
                    Copy(_index + 1);
                    return true;
                }
                else if (!verbatim && c == '\\')
                {
                    if (_index + 1 >= text.Length)
                    {
                        return false;
                    }

                    Copy(_index + 2);
                }
                else if (!verbatim && c == '\n')
                {
                    return false;
                }
                else if (dollars > 0 && c == '{' && At(text, _index + 1, '{'))
                {
                    Copy(_index + 2);
                }
                else if (dollars > 0 && c == '{')
                {
                    Copy(_index + 1);
                    if (!Code(inHole: true))
                    {
                        return false;
                    }

                    Copy(_index + 1);
                }
                else
                {
                    Copy(_index + 1);
                }
            }

            return false;
        }

        // A character between '': `'x'`, an escape such as `'\''`, or a character of two halves. In Rust a `'` that
        // is none of these is a lifetime or a label.
        private bool Character()
        {
            if (At(text, _index + 1, '\\'))
            {
                var end = text.IndexOf('\'', _index + 3);
                if (end < 0 || text.AsSpan(_index, end - _index).Contains('\n'))
                {
                    return false;
                }

                Copy(end + 1);
                return true;
            }

            var width = _index + 1 < text.Length && char.IsHighSurrogate(text[_index + 1]) ? 2 : 1;
            if (At(text, _index + 1 + width, '\'') && !At(text, _index + 1, '\n'))
            {
                Copy(_index + 2 + width);
                return true;
            }

            if (rust)
            {
                Copy(_index + 1);
                return true;
            }

            return false;
        }

        // The length of a Rust text's prefix at the index (`b`, `c`, `r`, `br`, `cr`, and the `#`s of a raw text)
        // when a `"` follows it and it starts a word; 0 otherwise.
        private int RustPrefix()
        {
            if (AfterWord() || text[_index] is not ('b' or 'c' or 'r'))
            {
                return 0;
            }

            var at = _index + 1;
            if (text[_index] is 'b' or 'c' && At(text, at, 'r'))
            {
                at++;
            }

            var raw = text[at - 1] == 'r';
            while (raw && At(text, at, '#'))
            {
                at++;
            }

            return At(text, at, '"') ? at - _index : 0;
        }

        private bool RustLiteral()
        {
            if (text[_index] == '\'')
            {
                return Character();
            }

            var prefix = RustPrefix();
            var hashes = text.AsSpan(_index, prefix).Count('#');
            var raw = prefix > 0 && text.AsSpan(_index, prefix).Contains('r');
            var start = _index;
            _index += prefix + 1;
            if (raw)
            {
                var end = text.IndexOf("\"" + new string('#', hashes), _index, StringComparison.Ordinal);
                if (end < 0)
                {
                    return false;
                }

                _index = start;
                Copy(end + 1 + hashes);
                return true;
            }

            while (_index < text.Length)
            {
                if (text[_index] == '\\')
                {
                    _index += 2;
                }
                else if (text[_index] == '"')
                {
                    _index++;
                    var end = _index;
                    _index = start;
                    Copy(end);
                    return true;
                }
                else
                {
                    _index++;
                }
            }

            return false;
        }
    }
}
