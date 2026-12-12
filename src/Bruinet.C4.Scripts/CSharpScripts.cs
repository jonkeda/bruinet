using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using Bruinet.C4.Scripting;
using Bruinet.Uat.Scripts;

namespace Bruinet.C4.Scripts;

/// <summary>
/// Runs a C4 model's C# scripts: compiled by Bruinet's script compiler against this process's assemblies, with the
/// script's context (<see cref="StructurizrScriptContext"/>) as its globals, each in a load context of its own that is
/// unloaded after the run.
/// </summary>
public sealed class CSharpScripts : IScriptHost
{
    private static readonly Lazy<ScriptReferences> References = new(ScriptReferences.OfThisProcess);

    /// <inheritdoc/>
    public void Run(string code, string? path, StructurizrScriptContext context)
    {
        ArgumentNullException.ThrowIfNull(code);
        ArgumentNullException.ThrowIfNull(context);
        var compiled = ScriptCompiler.Compile(code, path, References.Value, typeof(StructurizrScriptContext));
        if (!compiled.Succeeded)
        {
            throw new ScriptException("The script does not compile: " + string.Join("; ", compiled.Diagnostics.Where(d => d.Severity == ScriptSeverity.Error)));
        }

        RunCompiled(compiled, context);
    }

    // Not inlined: no reference to the script's assembly stays on this frame once it returns.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void RunCompiled(ScriptCompilation compiled, StructurizrScriptContext context)
    {
        var load = new AssemblyLoadContext("bruinet-c4-script", isCollectible: true);
        try
        {
            using var image = new MemoryStream([.. compiled.Image]);
            using var symbols = new MemoryStream([.. compiled.Symbols]);
            var factory = load.LoadFromStream(image, symbols).GetTypes()
                .Select(type => type.GetMethod("<Factory>", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic))
                .FirstOrDefault(method => method is not null)
                ?? throw new ScriptException("The compiled script has no entry.");
            var task = (Task<object>)factory.Invoke(null, [new object?[] { context, null }])!;
            task.GetAwaiter().GetResult();
        }
        catch (TargetInvocationException e) when (e.InnerException is { } inner)
        {
            throw new ScriptException(Describe(inner));
        }
        catch (Exception e) when (e is not (ScriptException or OutOfMemoryException))
        {
            throw new ScriptException(Describe(e));
        }
        finally
        {
            load.Unload();
        }
    }

    // The exception's type and message, and the script's line it came from.
    private static string Describe(Exception exception)
    {
        var frame = new System.Diagnostics.StackTrace(exception, fNeedFileInfo: true).GetFrames()
            .FirstOrDefault(each => each.GetFileName() is { Length: > 0 });
        var at = frame is null ? string.Empty : $" ({frame.GetFileName()}, line {frame.GetFileLineNumber()})";
        return $"{exception.GetType().Name}: {exception.Message}{at}";
    }
}
