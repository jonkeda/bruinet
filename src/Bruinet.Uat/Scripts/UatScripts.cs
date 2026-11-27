using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Runtime.Loader;
using Bruinet.Bdd.Runner;

namespace Bruinet.Uat.Scripts;

/// <summary>
/// Finds the script compiler for the runner: <c>Bruinet.Uat.Scripts</c> when the suite references it, else from the folder
/// <c>BRUINET_SCRIPTS</c> names (the <c>bruinet</c> tool's own), with its compiler beside it. A suite does not carry
/// Roslyn for a script it may never run.
/// </summary>
[Experimental("BRUINET010", UrlFormat = "https://github.com/jonkeda/bruinet/blob/main/docs/experimental.md#{0}")]
public static class UatScripts
{
    /// <summary>The variable that names the folder with the script compiler.</summary>
    public const string Variable = "BRUINET_SCRIPTS";

    /// <summary>The compiler's assembly name.</summary>
    public const string AssemblyName = "Bruinet.Uat.Scripts";

    /// <summary>The compiler's runner type, which implements <see cref="IUatScriptRunner"/>.</summary>
    public const string RunnerType = "Bruinet.Uat.Scripts.ScriptRunner";

    private static readonly object Gate = new();
    private static IUatScriptRunner? _runner;

    /// <summary>The runner, loaded once; null with why when there is no compiler to load.</summary>
    /// <param name="read">Reads a process variable; <see cref="Environment.GetEnvironmentVariable(string)"/> by default.</param>
    public static (IUatScriptRunner? Runner, string? Reason) Load(Func<string, string?>? read = null)
    {
        lock (Gate)
        {
            if (_runner is not null)
            {
                return (_runner, null);
            }

            var folder = (read ?? Environment.GetEnvironmentVariable)(Variable);
            var path = folder is { Length: > 0 } ? Path.Combine(folder, AssemblyName + ".dll") : null;
            Assembly assembly;
            if (path is not null && File.Exists(path))
            {
                // A context of its own: the suite may carry another Roslyn (Blazor's tooling does), which the runner's
                // context has already; Bruinet and the suite still come from the runner's, so their types are shared.
                assembly = new CompilerContext(Path.GetFullPath(folder!)).LoadFromAssemblyPath(Path.GetFullPath(path));
            }
            else
            {
                try
                {
                    assembly = Assembly.Load(new AssemblyName(AssemblyName));
                }
                catch (FileNotFoundException)
                {
                    return (null, $"This runner has no script compiler: the suite does not reference {AssemblyName}, and {Variable} "
                        + (path is null ? "is not set (bruinet sets it)." : $"names {folder}, which has no {AssemblyName}.dll."));
                }
            }

            var type = assembly.GetType(RunnerType, throwOnError: true)!;
            _runner = (IUatScriptRunner)Activator.CreateInstance(type)!;
            return (_runner, null);
        }
    }

    // The compiler's own assemblies from its folder; everything else from the runner's context.
    private sealed class CompilerContext(string folder) : AssemblyLoadContext("bruinet-script-compiler")
    {
        protected override Assembly? Load(AssemblyName assemblyName)
        {
            var name = assemblyName.Name;
            if (name is null || !(name == AssemblyName || name.StartsWith("Microsoft.CodeAnalysis", StringComparison.Ordinal)))
            {
                return null;
            }

            var path = Path.Combine(folder, name + ".dll");
            return File.Exists(path) ? LoadFromAssemblyPath(path) : null;
        }
    }

    /// <summary>A script's answer when it could not run at all.</summary>
    /// <param name="message">Why.</param>
    internal static BddRunnerScriptResult NotRun(string message) => new("error", null, null, null, string.Empty, [], message, 0);
}
