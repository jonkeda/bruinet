using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using Microsoft.CodeAnalysis;

namespace Bruinet.Uat.Scripts;

/// <summary>
/// The assemblies a script compiles against: the suite's, as the runner sees them. A script has no <c>#r</c>: what
/// the suite references is what the script may use.
/// </summary>
[Experimental("BRUINET010", UrlFormat = "https://github.com/jonkeda/bruinet/blob/main/docs/experimental.md#{0}")]
public sealed class ScriptReferences
{
    private readonly Lazy<IReadOnlyList<MetadataReference>> _metadata;

    private ScriptReferences(IReadOnlyList<string> files)
    {
        Files = files;
        _metadata = new Lazy<IReadOnlyList<MetadataReference>>(() => [.. files.Select(file => MetadataReference.CreateFromFile(file))]);
    }

    /// <summary>The assembly files, one per assembly name.</summary>
    public IReadOnlyList<string> Files { get; }

    /// <summary>
    /// This process's: the trusted platform assemblies (a runner started on the suite's deps file lists the suite's
    /// own there) and every loaded assembly that has a file, the globals' among them.
    /// </summary>
    public static ScriptReferences OfThisProcess()
    {
        var trusted = (AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") as string ?? string.Empty)
            .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries);
        var loaded = AppDomain.CurrentDomain.GetAssemblies()
            .Where(assembly => !assembly.IsDynamic && !string.IsNullOrEmpty(assembly.Location))
            .Select(assembly => assembly.Location);
        return Of([typeof(ScriptContext).Assembly.Location, .. loaded, .. trusted]);
    }

    /// <summary>The given files: the first of each assembly name wins, and a file without metadata (a native one) is left out.</summary>
    /// <param name="files">Assembly files.</param>
    public static ScriptReferences Of(IEnumerable<string> files)
    {
        ArgumentNullException.ThrowIfNull(files);
        var byName = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var file in files)
        {
            var name = Path.GetFileNameWithoutExtension(file);
            if (!byName.ContainsKey(name) && File.Exists(file) && IsManaged(file))
                byName[name] = file;
        }

        return new ScriptReferences([.. byName.Values]);
    }

    // Read once: a reference holds the file's metadata, and a runner compiles many scripts against the same suite.
    internal IReadOnlyList<MetadataReference> Metadata() => _metadata.Value;

    private static bool IsManaged(string file)
    {
        try
        {
            AssemblyName.GetAssemblyName(file);
            return true;
        }
        catch (BadImageFormatException)
        {
            return false;
        }
    }
}
