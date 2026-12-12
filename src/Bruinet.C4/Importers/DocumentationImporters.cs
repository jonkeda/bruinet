using System.Globalization;
using System.Text.RegularExpressions;
using Bruinet.C4.Models;

namespace Bruinet.C4.Importers;

// Ported from com.structurizr.importer.documentation (Structurizr, Apache 2.0), modified: images are not imported, and
// a problem is an ImportException with upstream's message.
internal interface IDocumentationImporter
{
    void Exclude(string regex);

    void Import(IDocumentable documentable, string path);
}

internal sealed class ImportException(string message) : Exception(message);

// The importers the DSL names by a short type (adrtools, madr, log4brains) or by upstream's class name.
internal static class KnownImporters
{
    private const string Package = "com.structurizr.importer.documentation.";

    public const string DefaultDocumentation = Package + "DefaultDocumentationImporter";

    public const string DefaultDecisions = Package + "AdrToolsDecisionImporter";

    private static readonly Dictionary<string, Func<IDocumentationImporter>> BuiltIn = new(StringComparer.Ordinal)
    {
        [DefaultDocumentation] = () => new DefaultDocumentationImporter(),
        [Package + "RecursiveDefaultDocumentationImporter"] = () => new RecursiveDefaultDocumentationImporter(),
        [DefaultDecisions] = () => new AdrToolsDecisionImporter(),
        [Package + "MadrDecisionImporter"] = () => new MadrDecisionImporter(),
        [Package + "Log4brainsDecisionImporter"] = () => new Log4brainsDecisionImporter(),
    };

    public static readonly IReadOnlyDictionary<string, string> DecisionTypes = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["adrtools"] = DefaultDecisions,
        ["madr"] = Package + "MadrDecisionImporter",
        ["log4brains"] = Package + "Log4brainsDecisionImporter",
    };

    // An importer of Bruinet.C4's own, or null when the name is of another type: code that only a flag lets run.
    public static IDocumentationImporter? Find(string name) => BuiltIn.TryGetValue(name, out var make) ? make() : null;

    internal static bool Excluded(IEnumerable<string> excludes, string name) =>
        excludes.Any(e => name == e || Regex.IsMatch(name, "\\A(?:" + e + ")\\z", RegexOptions.None, TimeSpan.FromSeconds(1)));

    internal static void CheckPath(IDocumentable documentable, string path)
    {
        ArgumentNullException.ThrowIfNull(documentable);
        if (!File.Exists(path) && !Directory.Exists(path))
        {
            throw new ImportException(Path.GetFullPath(path) + " does not exist.");
        }
    }

    internal static string Read(string file) => File.ReadAllText(file).Replace("\r", string.Empty, StringComparison.Ordinal);

    internal static DateTime ParseDate(string text, string format) =>
        DateTime.ParseExact(text.Trim(), format, CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal);
}

// Markdown and AsciiDoc files of a folder, or one file, as sections, sorted by name.
internal class DefaultDocumentationImporter : IDocumentationImporter
{
    private static readonly string[] MarkdownExtensions = [".md", ".markdown", ".text"];
    private static readonly string[] AsciiDocExtensions = [".asciidoc", ".adoc", ".asc"];

    private readonly HashSet<string> excludes = new(StringComparer.Ordinal);

    public void Exclude(string regex)
    {
        if (string.IsNullOrEmpty(regex))
        {
            throw new ArgumentException("A regex must be provided.", nameof(regex));
        }

        excludes.Add(regex);
    }

    public void Import(IDocumentable documentable, string path)
    {
        KnownImporters.CheckPath(documentable, path);
        var before = documentable.Documentation.Sections.Count;
        if (Directory.Exists(path))
        {
            ImportFolder(documentable, path);
        }
        else
        {
            ImportFile(documentable, path);
        }

        var root = Path.GetFullPath(path);
        foreach (var section in documentable.Documentation.Sections.Skip(before))
        {
            section.Filename = section.Filename.Replace(root, string.Empty, StringComparison.Ordinal).TrimStart('/', '\\').Replace('\\', '/');
        }
    }

    protected virtual void ImportFolder(IDocumentable documentable, string folder)
    {
        foreach (var file in Directory.GetFiles(folder).Where(f => !Path.GetFileName(f).StartsWith('.')).Order(StringComparer.Ordinal))
        {
            ImportFile(documentable, file);
        }
    }

    protected void ImportFile(IDocumentable documentable, string file)
    {
        var name = Path.GetFileName(file);
        var extension = name.Contains('.', StringComparison.Ordinal) ? name[name.LastIndexOf('.')..] : string.Empty;
        var markdown = MarkdownExtensions.Contains(extension);
        if ((markdown || AsciiDocExtensions.Contains(extension)) && !KnownImporters.Excluded(excludes, name))
        {
            var section = new Section(markdown ? DocumentationFormat.Markdown : DocumentationFormat.AsciiDoc, File.ReadAllText(file))
            {
                Filename = Path.GetFullPath(file),
            };
            documentable.Documentation.AddSection(section);
        }
    }
}

// The same, with the files of the folders below too.
internal sealed class RecursiveDefaultDocumentationImporter : DefaultDocumentationImporter
{
    protected override void ImportFolder(IDocumentable documentable, string folder)
    {
        var entries = Directory.GetFileSystemEntries(folder).Order(StringComparer.Ordinal);
        foreach (var entry in entries)
        {
            if (Directory.Exists(entry))
            {
                ImportFolder(documentable, entry);
            }
            else if (!Path.GetFileName(entry).StartsWith('.'))
            {
                ImportFile(documentable, entry);
            }
        }
    }
}

// What the decision importers share: excludes, a folder of Markdown files, links between decisions, and a decision's
// filename in another decision's content made a link to it (#id).
internal abstract class DecisionImporter : IDocumentationImporter
{
    private readonly HashSet<string> excludes = new(StringComparer.Ordinal);

    public void Exclude(string regex)
    {
        if (string.IsNullOrEmpty(regex))
        {
            throw new ArgumentException("A regex must be provided.", nameof(regex));
        }

        excludes.Add(regex);
    }

    public void Import(IDocumentable documentable, string path)
    {
        KnownImporters.CheckPath(documentable, path);
        if (!Directory.Exists(path))
        {
            throw new ImportException(Path.GetFullPath(path) + " is not a directory.");
        }

        var byFilename = new Dictionary<string, Decision>(StringComparer.Ordinal);
        var decisions = new List<Decision>();
        var files = Directory.GetFiles(path).Select(Path.GetFileName).OfType<string>().Where(IsDecision).Order(StringComparer.Ordinal);
        foreach (var name in files.Where(n => !KnownImporters.Excluded(excludes, n)))
        {
            var decision = Read(Path.Combine(path, name), decisions.Count + 1);
            try
            {
                documentable.Documentation.AddDecision(decision);
            }
            catch (ArgumentException e)
            {
                throw new ImportException($"{name}: {e.Message}");
            }

            decisions.Add(decision);
            byFilename[name] = decision;
        }

        foreach (var decision in decisions)
        {
            foreach (var (description, target) in Links(decision.Content.Split('\n')))
            {
                if (byFilename.TryGetValue(target, out var to))
                {
                    decision.Links.Add(new DecisionLink(to.Id, description));
                }
            }

            foreach (var (filename, to) in byFilename)
            {
                decision.Content = decision.Content.Replace(filename, "#" + Uri.EscapeDataString(to.Id), StringComparison.Ordinal);
            }
        }
    }

    protected abstract bool IsDecision(string filename);

    // The decision in a file; number is its place among the decisions read so far, from 1.
    protected abstract Decision Read(string file, int number);

    protected abstract IEnumerable<(string Description, string Target)> Links(string[] lines);

    protected static string IdOf(string filename) =>
        int.Parse(filename[..4], NumberStyles.None, CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture);
}

// adr-tools: NNNN-title.md, "# N. Title", "Date: yyyy-MM-dd", the status as the first word under "## Status".
internal sealed partial class AdrToolsDecisionImporter : DecisionImporter
{
    protected override bool IsDecision(string filename) => filename.EndsWith(".md", StringComparison.Ordinal);

    protected override Decision Read(string file, int number)
    {
        var content = KnownImporters.Read(file);
        var lines = content.Split('\n');
        var title = lines[0];
        var date = lines.FirstOrDefault(l => l.StartsWith("Date: ", StringComparison.Ordinal));
        string id;
        try
        {
            id = IdOf(Path.GetFileName(file));
        }
        catch (FormatException)
        {
            throw new ImportException($"{Path.GetFileName(file)}: an adr-tools decision's name starts with its number, as 0001-title.md");
        }

        return new Decision(id)
        {
            Content = content,
            Title = title.IndexOf('.', StringComparison.Ordinal) is var dot and >= 0 && dot + 2 <= title.Length ? title[(dot + 2)..] : title,
            Date = date is null ? DateTime.Now : KnownImporters.ParseDate(date["Date: ".Length..], "yyyy-MM-dd"),
            Status = Status(lines),
        };
    }

    private static string Status(string[] lines)
    {
        var inStatus = false;
        foreach (var line in lines)
        {
            if (!inStatus)
            {
                inStatus = line.StartsWith("## Status", StringComparison.Ordinal);
            }
            else if (line.Length > 0)
            {
                var status = line.Split(' ')[0];
                return status == "Superceded" ? "Superseded" : status;
            }
        }

        return "Proposed";
    }

    protected override IEnumerable<(string Description, string Target)> Links(string[] lines)
    {
        var inStatus = false;
        foreach (var line in lines)
        {
            if (!inStatus)
            {
                inStatus = line.StartsWith("## Status", StringComparison.Ordinal);
            }
            else if (line.StartsWith("## Context", StringComparison.Ordinal))
            {
                yield break;
            }
            else if (Link().Match(line) is { Success: true } match)
            {
                yield return (match.Groups[1].Value, match.Groups[2].Value);
            }
        }
    }

    [GeneratedRegex(@"(.*) \[.*]\((.*)\)")]
    private static partial Regex Link();
}

// MADR: NNNN-title.md, the title from the first "# " line, the status and date from the front matter (default accepted).
internal sealed partial class MadrDecisionImporter : DecisionImporter
{
    protected override bool IsDecision(string filename) => FileName().IsMatch(filename);

    protected override Decision Read(string file, int number)
    {
        var content = KnownImporters.Read(file);
        var withoutFrontMatter = FrontMatter().Replace(content, string.Empty, 1);
        var lines = content.Split('\n');
        var date = FrontMatterValue(lines, "date: ");
        return new Decision(IdOf(Path.GetFileName(file)))
        {
            Content = withoutFrontMatter,
            Title = withoutFrontMatter.Split('\n').FirstOrDefault(l => l.StartsWith("# ", StringComparison.Ordinal))?[2..] ?? "Title",
            Date = date is null ? File.GetLastWriteTime(file) : KnownImporters.ParseDate(date, "yyyy-MM-dd"),
            Status = FrontMatterValue(lines, "status: ") ?? "accepted",
        };
    }

    private static string? FrontMatterValue(string[] lines, string prefix)
    {
        if (!lines[0].StartsWith("---", StringComparison.Ordinal))
        {
            return null;
        }

        foreach (var line in lines.Skip(1))
        {
            if (line.StartsWith("---", StringComparison.Ordinal))
            {
                return null;
            }

            if (line.StartsWith(prefix, StringComparison.Ordinal))
            {
                return line[prefix.Length..];
            }
        }

        return null;
    }

    protected override IEnumerable<(string Description, string Target)> Links(string[] lines) =>
        lines.SelectMany(l => Link().Matches(l)).Select(m => ("Links to", m.Groups[1].Value));

    [GeneratedRegex(@"\A\d{4}-.+?.md\z")]
    private static partial Regex FileName();

    [GeneratedRegex(@"^---\n(^.*\n)*?---\n", RegexOptions.Multiline)]
    private static partial Regex FrontMatter();

    [GeneratedRegex(@"\[.*]\((.*)\)")]
    private static partial Regex Link();
}

// Log4brains: yyyyMMdd-title.md numbered in order from 1, "# Title", "- Date: ", "- Status: ", links under "## Links".
internal sealed partial class Log4brainsDecisionImporter : DecisionImporter
{
    protected override bool IsDecision(string filename) => FileName().IsMatch(filename);

    protected override Decision Read(string file, int number)
    {
        var content = KnownImporters.Read(file);
        var lines = content.Split('\n');
        var date = lines.FirstOrDefault(l => l.StartsWith("- Date: ", StringComparison.Ordinal));
        var status = lines.FirstOrDefault(l => l.StartsWith("- Status: ", StringComparison.Ordinal))?["- Status: ".Length..] ?? string.Empty;
        return new Decision(number.ToString(CultureInfo.InvariantCulture))
        {
            Content = content,
            Title = lines[0].Length >= 2 ? lines[0][2..] : lines[0],
            Date = date is null ? KnownImporters.ParseDate(Path.GetFileName(file)[..8], "yyyyMMdd") : KnownImporters.ParseDate(date["- Date: ".Length..], "yyyy-MM-dd"),
            Status = status.StartsWith("superseded", StringComparison.Ordinal) ? "superseded" : status,
        };
    }

    protected override IEnumerable<(string Description, string Target)> Links(string[] lines)
    {
        var inLinks = false;
        foreach (var line in lines)
        {
            if (line.StartsWith("- Status: ", StringComparison.Ordinal) && StatusLink().Match(line) is { Success: true } status)
            {
                yield return (status.Groups[1].Value, status.Groups[2].Value);
            }

            inLinks |= line.StartsWith("## Links", StringComparison.Ordinal);
            if (inLinks && Link().Match(line) is { Success: true } match)
            {
                yield return (match.Groups[1].Value, match.Groups[2].Value);
            }
        }
    }

    [GeneratedRegex(@"\A\d{8}-.+?.md\z")]
    private static partial Regex FileName();

    [GeneratedRegex(@"- Status: (.*) \[.*]\((.*)\)")]
    private static partial Regex StatusLink();

    [GeneratedRegex(@"- (.*) \[.*]\((.*)\)")]
    private static partial Regex Link();
}
