using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Bruinet.Bridges;

/// <summary>
/// The JSON of the bridge, read and written by hand: the System.Web part runs inside the old app, and a JSON package
/// there could clash with the app's own. An object is a <see cref="Dictionary{TKey, TValue}"/>, an array a
/// <see cref="List{T}"/>, a number a <see cref="JsonNumber"/> as it was written.
/// </summary>
internal static class Json
{
    public static string Write(object? value)
    {
        var text = new StringBuilder();
        Write(text, value);
        return text.ToString();
    }

    private static void Write(StringBuilder text, object? value)
    {
        switch (value)
        {
            case null:
                text.Append("null");
                break;
            case bool flag:
                text.Append(flag ? "true" : "false");
                break;
            case int number:
                text.Append(number.ToString(CultureInfo.InvariantCulture));
                break;
            case JsonNumber number:
                text.Append(number.Text);
                break;
            case string word:
                WriteString(text, word);
                break;
            case Dictionary<string, object?> fields:
                text.Append('{');
                var first = true;
                foreach (var field in fields)
                {
                    text.Append(first ? "" : ", ");
                    first = false;
                    WriteString(text, field.Key);
                    text.Append(": ");
                    Write(text, field.Value);
                }

                text.Append('}');
                break;
            case List<object?> items:
                text.Append('[');
                for (var i = 0; i < items.Count; i++)
                {
                    text.Append(i == 0 ? "" : ", ");
                    Write(text, items[i]);
                }

                text.Append(']');
                break;
            default:
                throw new ArgumentException($"The bridge writes no {value.GetType().Name} as JSON.", nameof(value));
        }
    }

    private static void WriteString(StringBuilder text, string value)
    {
        text.Append('"');
        foreach (var character in value)
        {
            switch (character)
            {
                case '"':
                    text.Append("\\\"");
                    break;
                case '\\':
                    text.Append("\\\\");
                    break;
                case '\n':
                    text.Append("\\n");
                    break;
                case '\r':
                    text.Append("\\r");
                    break;
                case '\t':
                    text.Append("\\t");
                    break;
                default:
                    if (character < ' ')
                    {
                        text.Append("\\u").Append(((int)character).ToString("x4", CultureInfo.InvariantCulture));
                    }
                    else
                    {
                        text.Append(character);
                    }

                    break;
            }
        }

        text.Append('"');
    }

    /// <summary>Reads one JSON value, and nothing after it but white space.</summary>
    public static bool TryParse(string text, out object? value)
    {
        var reader = new Reader(text);
        try
        {
            value = reader.Value();
            reader.Space();
            return reader.AtEnd;
        }
        catch (FormatException)
        {
            value = null;
            return false;
        }
    }

    private sealed class Reader(string text)
    {
        private int _at;

        public bool AtEnd => _at == text.Length;

        public void Space()
        {
            while (_at < text.Length && text[_at] is ' ' or '\t' or '\r' or '\n')
            {
                _at++;
            }
        }

        public object? Value()
        {
            Space();
            if (AtEnd)
            {
                throw new FormatException("No value.");
            }

            switch (text[_at])
            {
                case '{':
                    return Object();
                case '[':
                    return Array();
                case '"':
                    return String();
                case 't':
                    Word("true");
                    return true;
                case 'f':
                    Word("false");
                    return false;
                case 'n':
                    Word("null");
                    return null;
                default:
                    return Number();
            }
        }

        private Dictionary<string, object?> Object()
        {
            var fields = new Dictionary<string, object?>(StringComparer.Ordinal);
            _at++;
            Space();
            if (Take('}'))
            {
                return fields;
            }

            do
            {
                Space();
                if (_at >= text.Length || text[_at] != '"')
                {
                    throw new FormatException("A name in quotes.");
                }

                var name = String();
                Space();
                Expect(':');
                fields[name] = Value();
                Space();
            }
            while (Take(','));

            Expect('}');
            return fields;
        }

        private List<object?> Array()
        {
            var items = new List<object?>();
            _at++;
            Space();
            if (Take(']'))
            {
                return items;
            }

            do
            {
                items.Add(Value());
                Space();
            }
            while (Take(','));

            Expect(']');
            return items;
        }

        private string String()
        {
            var value = new StringBuilder();
            _at++;
            while (true)
            {
                if (_at >= text.Length)
                {
                    throw new FormatException("A string without its end.");
                }

                var character = text[_at++];
                if (character == '"')
                {
                    return value.ToString();
                }

                if (character != '\\')
                {
                    value.Append(character);
                    continue;
                }

                if (_at >= text.Length)
                {
                    throw new FormatException("An escape without its end.");
                }

                var escape = text[_at++];
                switch (escape)
                {
                    case '"' or '\\' or '/':
                        value.Append(escape);
                        break;
                    case 'b':
                        value.Append('\b');
                        break;
                    case 'f':
                        value.Append('\f');
                        break;
                    case 'n':
                        value.Append('\n');
                        break;
                    case 'r':
                        value.Append('\r');
                        break;
                    case 't':
                        value.Append('\t');
                        break;
                    case 'u' when Hex4(out var code):
                        value.Append((char)code);
                        _at += 4;
                        break;
                    default:
                        throw new FormatException("An escape JSON does not have.");
                }
            }
        }

        /// <summary>The four hex digits of a <c>\u</c> escape, read by hand: the same on both frameworks.</summary>
        private bool Hex4(out int code)
        {
            code = 0;
            if (_at + 4 > text.Length)
            {
                return false;
            }

            for (var i = _at; i < _at + 4; i++)
            {
                var digit = text[i] switch
                {
                    >= '0' and <= '9' => text[i] - '0',
                    >= 'a' and <= 'f' => text[i] - 'a' + 10,
                    >= 'A' and <= 'F' => text[i] - 'A' + 10,
                    _ => -1,
                };
                if (digit < 0)
                {
                    return false;
                }

                code = (code * 16) + digit;
            }

            return true;
        }

        private JsonNumber Number()
        {
            var start = _at;
            Take('-');
            if (!Digits())
            {
                throw new FormatException("A number without digits.");
            }

            if (Take('.') && !Digits())
            {
                throw new FormatException("A fraction without digits.");
            }

            if (_at < text.Length && text[_at] is 'e' or 'E')
            {
                _at++;
                _ = Take('+') || Take('-');
                if (!Digits())
                {
                    throw new FormatException("An exponent without digits.");
                }
            }

            return new JsonNumber(text.Substring(start, _at - start));
        }

        private bool Digits()
        {
            var start = _at;
            while (_at < text.Length && text[_at] is >= '0' and <= '9')
            {
                _at++;
            }

            return _at > start;
        }

        private void Word(string word)
        {
            if (string.CompareOrdinal(text, _at, word, 0, word.Length) != 0)
            {
                throw new FormatException("A word JSON does not have.");
            }

            _at += word.Length;
        }

        private bool Take(char character)
        {
            if (_at < text.Length && text[_at] == character)
            {
                _at++;
                return true;
            }

            return false;
        }

        private void Expect(char character)
        {
            if (!Take(character))
            {
                throw new FormatException($"A '{character}'.");
            }
        }
    }
}

/// <summary>A JSON number as it was written: whether it is a whole number is the verb's to say.</summary>
internal sealed class JsonNumber(string text)
{
    public string Text { get; } = text;
}
