using System.Text;
using System.Text.RegularExpressions;

namespace Bruinet.Migrate;

internal static partial class CodeEdges
{
    // As much of TOML as a Cargo.toml's dependencies need: tables, dotted and quoted keys, strings, booleans and inline
    // tables, read as flat keys per table (`domain.path`). Arrays and other values are read as their text and not used.
    // Not a TOML parser: a manifest that only a full one reads gives fewer edges, never wrong ones.
    internal static partial class Toml
    {
        public static Dictionary<string, Dictionary<string, string>> Read(string file)
        {
            var tables = new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);
            var table = tables[""] = new Dictionary<string, string>(StringComparer.Ordinal);
            var lines = File.ReadAllLines(file);
            for (var i = 0; i < lines.Length; i++)
            {
                var line = WithoutComment(lines[i]).Trim();
                if (line.Length == 0)
                    continue;
                if (line.StartsWith("[[", StringComparison.Ordinal))
                {
                    table = new Dictionary<string, string>(StringComparer.Ordinal);
                    continue;
                }

                if (line.StartsWith('['))
                {
                    var name = string.Join('.', Keys(line.Trim('[', ']')));
                    if (!tables.TryGetValue(name, out table!))
                        table = tables[name] = new Dictionary<string, string>(StringComparer.Ordinal);
                    continue;
                }

                var equals = KeyEnd(line);
                if (equals < 0)
                    continue;
                var key = string.Join('.', Keys(line[..equals]));
                var value = line[(equals + 1)..].Trim();
                while (Open(value) && i + 1 < lines.Length)
                    value += " " + WithoutComment(lines[++i]).Trim();
                Put(table, key, value);
            }

            return tables;
        }

        // The dependency tables, each as its dependencies' names with their keys: `domain = { path = "x" }` and
        // `[dependencies.domain] path = "x"` both give ("domain", {path: x}); `domain = "1"` gives ("domain", {"": 1}).
        public static IEnumerable<(string Section, Dictionary<string, Dictionary<string, string>> Entries)> Dependencies(Dictionary<string, Dictionary<string, string>> toml)
        {
            var sections = new Dictionary<string, Dictionary<string, Dictionary<string, string>>>(StringComparer.Ordinal);
            foreach (var (name, keys) in toml)
            {
                var match = DependencyTable().Match(name);
                if (!match.Success)
                    continue;
                var section = match.Groups["section"].Value;
                var prefix = match.Groups["name"].Success ? match.Groups["name"].Value + "." : "";
                if (!sections.TryGetValue(section, out var entries))
                    entries = sections[section] = new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);
                foreach (var (key, value) in keys)
                {
                    var full = prefix + key;
                    var dot = full.IndexOf('.', StringComparison.Ordinal);
                    var dependency = dot < 0 ? full : full[..dot];
                    if (!entries.TryGetValue(dependency, out var of))
                        of = entries[dependency] = new Dictionary<string, string>(StringComparer.Ordinal);
                    of[dot < 0 ? "" : full[(dot + 1)..]] = value;
                }
            }

            return sections.Select(s => (s.Key, s.Value));
        }

        [GeneratedRegex(@"^(?<section>(?:.*\.)?(?:dev-|build-)?dependencies)(?:\.(?<name>[^.]+))?$")]
        private static partial Regex DependencyTable();

        private static void Put(Dictionary<string, string> table, string key, string value)
        {
            if (value.StartsWith('{'))
            {
                foreach (var part in Split(value.Trim().TrimStart('{').TrimEnd('}')))
                {
                    var equals = KeyEnd(part);
                    if (equals > 0)
                        Put(table, key + "." + string.Join('.', Keys(part[..equals])), part[(equals + 1)..].Trim());
                }

                return;
            }

            table[key] = value.StartsWith('"') || value.StartsWith('\'') ? Unquote(value) : value;
        }

        // The parts of an inline table, split at commas outside quotes and brackets.
        private static IEnumerable<string> Split(string text)
        {
            var depth = 0;
            char? quote = null;
            var start = 0;
            for (var i = 0; i < text.Length; i++)
            {
                var c = text[i];
                if (quote is not null)
                {
                    if (c == quote)
                        quote = null;
                }
                else if (c is '"' or '\'')
                {
                    quote = c;
                }
                else if (c is '{' or '[')
                {
                    depth++;
                }
                else if (c is '}' or ']')
                {
                    depth--;
                }
                else if (c == ',' && depth == 0)
                {
                    yield return text[start..i].Trim();
                    start = i + 1;
                }
            }

            if (text[start..].Trim() is { Length: > 0 } last)
                yield return last;
        }

        private static bool Open(string value) =>
            value.Count(c => c is '[' or '{') > value.Count(c => c is ']' or '}');

        // Where the key ends: the first '=' outside quotes.
        private static int KeyEnd(string line)
        {
            char? quote = null;
            for (var i = 0; i < line.Length; i++)
            {
                if (quote is not null)
                {
                    if (line[i] == quote)
                        quote = null;
                }
                else if (line[i] is '"' or '\'')
                {
                    quote = line[i];
                }
                else if (line[i] == '=')
                {
                    return i;
                }
            }

            return -1;
        }

        private static IEnumerable<string> Keys(string key)
        {
            var part = new StringBuilder();
            char? quote = null;
            foreach (var c in key.Trim())
            {
                if (quote is not null)
                {
                    if (c == quote)
                        quote = null;
                    else
                        part.Append(c);
                }
                else if (c is '"' or '\'')
                {
                    quote = c;
                }
                else if (c == '.')
                {
                    yield return part.ToString().Trim();
                    part.Clear();
                }
                else
                {
                    part.Append(c);
                }
            }

            yield return part.ToString().Trim();
        }

        private static string Unquote(string value)
        {
            var quote = value[0];
            var end = value.IndexOf(quote, 1);
            return end < 0 ? value[1..] : value[1..end];
        }

        private static string WithoutComment(string line)
        {
            char? quote = null;
            for (var i = 0; i < line.Length; i++)
            {
                if (quote is not null)
                {
                    if (line[i] == quote)
                        quote = null;
                }
                else if (line[i] is '"' or '\'')
                {
                    quote = line[i];
                }
                else if (line[i] == '#')
                {
                    return line[..i];
                }
            }

            return line;
        }
    }
}
