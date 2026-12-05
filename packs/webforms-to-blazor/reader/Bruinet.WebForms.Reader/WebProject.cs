using System.Text;
using System.Xml.Linq;

namespace Bruinet.WebForms.Reader;

/// <summary>
/// The web project in the source: its folder, its files, and what IIS serves of them by itself. Its folder is the
/// app's root: an address is a path from there.
/// </summary>
internal sealed class WebProject
{
    /// <summary>Folders of tools and builds, anywhere: one warning for the folder, nothing in it is read.</summary>
    private static readonly HashSet<string> Skipped = new(StringComparer.OrdinalIgnoreCase) { "bin", "obj", "packages", "node_modules", ".vs", ".git", ".vscode", ".idea", "TestResults" };

    /// <summary>ASP.NET's own folders whose code belongs to the app as a whole.</summary>
    private static readonly HashSet<string> AppFolders = new(StringComparer.OrdinalIgnoreCase) { "App_Start", "App_Code" };

    private readonly HashSet<string> _mime;
    private readonly HashSet<string> _denied;
    private readonly HashSet<string> _hidden;

    private WebProject(string root, string folder, IReadOnlyList<string> files, IisRules rules)
    {
        Root = root;
        Folder = folder;
        Files = files;
        Prefix = Path.GetRelativePath(root, folder) is "." ? "" : Path.GetRelativePath(root, folder).Replace('\\', '/') + "/";
        _mime = new HashSet<string>(rules.Mime, StringComparer.OrdinalIgnoreCase);
        _denied = new HashSet<string>(rules.Denied, StringComparer.OrdinalIgnoreCase);
        _hidden = new HashSet<string>(rules.Hidden, StringComparer.OrdinalIgnoreCase);
        DefaultDocuments = rules.DefaultDocuments;
    }

    /// <summary>The source's root, as given.</summary>
    public string Root { get; }

    /// <summary>The web project's folder: the one with the Web.config and the pages.</summary>
    public string Folder { get; }

    /// <summary>The web project's folder from the source's root, with a slash at its end; empty when they are one.</summary>
    public string Prefix { get; }

    /// <summary>The web project's files, from its folder, with forward slashes, in order.</summary>
    public IReadOnlyList<string> Files { get; }

    public IReadOnlyList<string> DefaultDocuments { get; private set; }

    /// <summary>A file of the web project, from the source's root.</summary>
    public string SourcePath(string file) => Prefix + file;

    public string FullPath(string file) => Path.Combine(Folder, file.Replace('/', Path.DirectorySeparatorChar));

    public string ReadText(string file) => File.ReadAllText(FullPath(file), Encoding.UTF8);

    /// <summary>Finds the web project under the root: the folder with a Web.config and pages. Warns of what is outside it.</summary>
    public static WebProject Find(string root, IisRules rules, List<string> warnings)
    {
        root = Path.GetFullPath(root);
        var all = new List<string>();
        Walk(root, root, all, warnings);
        var folders = all
            .Where(file => Path.GetFileName(file).Equals("Web.config", StringComparison.OrdinalIgnoreCase))
            .Select(file => Path.GetDirectoryName(file) ?? "")
            .Where(folder => all.Any(file => file.StartsWith(folder, StringComparison.Ordinal) && IsMarkup(file)))
            .ToList();
        if (folders.Count != 1)
        {
            throw new ReaderException(folders.Count == 0
                ? $"{root}: no web project (a folder with a Web.config and pages) under it"
                : $"{root}: {folders.Count} web projects under it ({string.Join(", ", folders)}); the reader reads one");
        }

        var folder = folders[0];
        var inside = new List<string>();
        foreach (var file in all)
        {
            var relative = Path.GetRelativePath(folder, file).Replace('\\', '/');
            if (relative.StartsWith("../", StringComparison.Ordinal))
            {
                warnings.Add($"{Path.GetRelativePath(root, file).Replace('\\', '/')}: outside the web project, not read");
            }
            else
            {
                inside.Add(relative);
            }
        }

        inside.Sort(StringComparer.Ordinal);
        var project = new WebProject(root, folder, inside, rules);
        project.ReadServingRules(warnings);
        return project;
    }

    private static bool IsMarkup(string file)
        => Path.GetExtension(file).ToUpperInvariant() is ".ASPX" or ".MASTER" or ".ASCX" or ".ASHX" or ".ASMX";

    private static void Walk(string root, string folder, List<string> files, List<string> warnings)
    {
        foreach (var directory in Directory.GetDirectories(folder).Order(StringComparer.Ordinal))
        {
            if (Skipped.Contains(Path.GetFileName(directory)))
            {
                warnings.Add($"{Path.GetRelativePath(root, directory).Replace('\\', '/')}/: a folder of tools or builds, not read");
                continue;
            }

            Walk(root, directory, files, warnings);
        }

        files.AddRange(Directory.GetFiles(folder).Order(StringComparer.Ordinal));
    }

    /// <summary>A Web.config adds and removes MIME types, denies extensions and hides folders, and names default documents.</summary>
    private void ReadServingRules(List<string> warnings)
    {
        var config = Files.FirstOrDefault(file => file.Equals("Web.config", StringComparison.OrdinalIgnoreCase));
        if (config is null)
        {
            return;
        }

        XDocument document;
        try
        {
            document = XDocument.Parse(ReadText(config));
        }
        catch (System.Xml.XmlException error)
        {
            warnings.Add($"{config}: not XML ({error.Message}); IIS's own serving rules are used");
            return;
        }

        foreach (var element in document.Descendants("staticContent").Elements())
        {
            var extension = (string?)element.Attribute("fileExtension");
            if (extension is null)
            {
                continue;
            }

            _ = element.Name.LocalName switch
            {
                "mimeMap" => _mime.Add(extension),
                "remove" => _mime.Remove(extension),
                _ => false,
            };
        }

        foreach (var element in document.Descendants("fileExtensions").Elements("add"))
        {
            if ((string?)element.Attribute("fileExtension") is { } extension && (string?)element.Attribute("allowed") is "false")
            {
                _denied.Add(extension);
            }
        }

        foreach (var element in document.Descendants("hiddenSegments").Elements("add"))
        {
            if ((string?)element.Attribute("segment") is { } segment)
            {
                _hidden.Add(segment);
            }
        }

        var documents = document.Descendants("defaultDocument").Elements("files").Elements().ToList();
        if (documents.Count > 0)
        {
            var list = DefaultDocuments.ToList();
            foreach (var element in documents)
            {
                var value = (string?)element.Attribute("value");
                if (element.Name.LocalName == "clear")
                {
                    list.Clear();
                }
                else if (value is not null && element.Name.LocalName == "add")
                {
                    list.Insert(0, value);
                }
                else if (value is not null && element.Name.LocalName == "remove")
                {
                    list.RemoveAll(item => item.Equals(value, StringComparison.OrdinalIgnoreCase));
                }
            }

            DefaultDocuments = list;
        }
    }

    /// <summary>Whether IIS serves the file as it is: a known MIME type, no hidden folder, no denied extension.</summary>
    public bool IsServed(string file)
    {
        var segments = file.Split('/');
        if (segments.Any(segment => _hidden.Contains(segment)))
        {
            return false;
        }

        var name = segments[^1];
        if (_denied.Any(denied => name.EndsWith(denied, StringComparison.OrdinalIgnoreCase)))
        {
            return false;
        }

        // IIS matches the longest extension it knows: ".dll.config" before ".config".
        return _mime.Any(extension => name.EndsWith(extension, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>The addresses at which a served file answers: its path, and its folder's when it is a default document.</summary>
    public IEnumerable<string> AddressesOf(string file)
    {
        yield return "/" + file;
        var name = Path.GetFileName(file);
        var folder = file[..^name.Length];
        if (DefaultDocuments.FirstOrDefault(document => Files.Any(other => other.Equals(folder + document, StringComparison.OrdinalIgnoreCase))) is { } first
            && first.Equals(name, StringComparison.OrdinalIgnoreCase))
        {
            yield return "/" + folder;
        }
    }

    /// <summary>
    /// The module of a file: its first folder, or <c>app</c> for a file at the root and in ASP.NET's App_Start and
    /// App_Code. A module is a folder name: letters, digits, <c>-</c> and <c>_</c>, in lower case.
    /// </summary>
    public static string ModuleOf(string file)
    {
        var slash = file.IndexOf('/', StringComparison.Ordinal);
        if (slash < 0 || AppFolders.Contains(file[..slash]))
        {
            return "app";
        }

        return FolderName(file[..slash]);
    }

    public static string FolderName(string name)
    {
        var text = new StringBuilder();
        foreach (var character in name.ToLowerInvariant())
        {
            text.Append(char.IsAsciiLetterOrDigit(character) || character is '-' or '_' ? character : '_');
        }

        return text.ToString();
    }

    /// <summary>
    /// The file an app-relative path names (<c>~/Scripts/a.js</c>, <c>/Scripts/a.js</c>, <c>Scripts\a.js</c>), as
    /// it is spelled among the files; null when there is none. IIS ignores case, and so does this.
    /// </summary>
    public string? FileAt(string path)
    {
        var clean = path.Replace('\\', '/');
        var cut = clean.IndexOfAny(['?', '#']);
        if (cut >= 0)
        {
            clean = clean[..cut];
        }

        clean = clean.StartsWith("~/", StringComparison.Ordinal) ? clean[2..] : clean.TrimStart('/');
        return Files.FirstOrDefault(file => file.Equals(clean, StringComparison.OrdinalIgnoreCase));
    }
}

/// <summary>What IIS serves by itself: the data file <c>iis-express.txt</c>, read from IIS Express 10's template.</summary>
internal sealed record IisRules(IReadOnlyList<string> Mime, IReadOnlyList<string> Denied, IReadOnlyList<string> Hidden, IReadOnlyList<string> DefaultDocuments)
{
    public static IisRules Load()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "iis-express.txt");
        var lines = File.ReadAllLines(path)
            .Where(line => line.Length > 0 && line[0] != '#')
            .Select(line => line.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            .ToDictionary(words => words[0], words => (IReadOnlyList<string>)words[1..], StringComparer.Ordinal);
        return new IisRules(lines["mime"], lines["denied"], lines["hidden"], lines["default"]);
    }
}

/// <summary>The reader cannot go on: the message says why.</summary>
internal sealed class ReaderException(string message) : Exception(message);
