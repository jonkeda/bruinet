using System.Text;
using System.Text.RegularExpressions;

namespace Bruinet.WebForms.Starter;

/// <summary>
/// The option <c>--database old=new</c> of <c>setup</c>: the app in the build copy gets a database of its own, so two
/// copies of one app on a machine do not share one. In the copy's Web.config every connection string whose
/// <c>Initial Catalog</c> or <c>Database</c> is the old name gets the new one, and in every <c>.sql</c> file of the
/// copy a line <c>USE [old]</c> becomes <c>USE [new]</c>. The source is not changed.
/// </summary>
internal static partial class DatabaseName
{
    /// <summary>The Web.config's text with the database renamed; refused when no connection string names it.</summary>
    public static string InWebConfig(string webConfig, string text, string from, string to)
    {
        var pattern = new Regex(
            $"(connectionString=\"[^\"]*?\\b(?:Initial Catalog|Database)\\s*=\\s*){Regex.Escape(from)}(?=\\s*[;\"])",
            RegexOptions.CultureInvariant | RegexOptions.IgnoreCase,
            TimeSpan.FromSeconds(1));
        return pattern.Count(text) > 0
            ? pattern.Replace(text, found => found.Groups[1].Value + to)
            : throw new StarterException($"{webConfig} has no connection string with the database {from}.");
    }

    /// <summary>Each <c>.sql</c> file under the folder whose <c>USE [old]</c> lines now name the new database; its
    /// other bytes are as they were.</summary>
    public static IReadOnlyList<string> InScripts(string folder, string from, string to)
    {
        var use = new Regex($"^(\\s*USE\\s+)\\[{Regex.Escape(from)}\\]", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase | RegexOptions.Multiline, TimeSpan.FromSeconds(1));
        var changed = new List<string>();
        foreach (var script in Directory.EnumerateFiles(folder, "*.sql", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
        {
            var bytes = File.ReadAllBytes(script);
            var bom = bytes.AsSpan().StartsWith(Encoding.UTF8.Preamble);
            var text = new UTF8Encoding(bom).GetString(bytes, bom ? 3 : 0, bytes.Length - (bom ? 3 : 0));
            if (use.IsMatch(text))
            {
                File.WriteAllText(script, use.Replace(text, found => $"{found.Groups[1].Value}[{to}]"), new UTF8Encoding(bom));
                changed.Add(script);
            }
        }

        return changed;
    }
}
