using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Runtime.Loader;
using System.Runtime.CompilerServices;
using Bruinet.Bdd.Runner;

namespace Bruinet.Uat.Scripts;

/// <summary>
/// Compiles and runs a script in the open scenario: its assembly in a load context of its own that is unloaded after the
/// run, so a warm runner does not grow by a script; everything else (the suite, Bruinet) comes from the runner's own.
/// </summary>
[Experimental("BRUINET010", UrlFormat = "https://github.com/jonkeda/bruinet/blob/main/docs/experimental.md#{0}")]
public sealed class ScriptRunner : IUatScriptRunner
{
    /// <summary>The most characters of console output kept.</summary>
    public const int OutputKept = 64 * 1024;

    // The runner's references, read once: by a script's run the suite is loaded, and its deps file lists the rest.
    private static readonly Lazy<ScriptReferences> References = new(ScriptReferences.OfThisProcess);

    // One script at a time writes to the console the runner captures.
    private static readonly SemaphoreSlim OneAtATime = new(1, 1);

    /// <summary>The load context of the newest run, to see that it was unloaded.</summary>
    internal static WeakReference? LastContext { get; private set; }

    /// <inheritdoc />
    public async Task<BddRunnerScriptResult> RunAsync(BddRunnerScript request, IUatScriptScope scope, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var clock = Stopwatch.StartNew();
        var compiled = ScriptCompiler.Compile(request.Code, request.Path, References.Value);
        var diagnostics = compiled.Diagnostics.Select(diagnostic => diagnostic.ToString()).ToList();
        if (!compiled.Succeeded)
        {
            return new BddRunnerScriptResult("error", null, null, null, string.Empty, diagnostics, "The script does not compile.", clock.ElapsedMilliseconds);
        }

        await OneAtATime.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return await RunCompiledAsync(request, compiled, scope, diagnostics, clock, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            OneAtATime.Release();
        }
    }

    // Not inlined: no reference to the script's assembly or its types stays on this frame once it returns.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static async Task<BddRunnerScriptResult> RunCompiledAsync(BddRunnerScript request, ScriptCompilation compiled, IUatScriptScope scope, List<string> diagnostics, Stopwatch clock, CancellationToken cancellationToken)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(Math.Max(1, request.TimeoutSeconds)));
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeout.Token);
        var output = new StringWriter(CultureInfo());
        var console = Console.Out;
        var context = new ScriptLoadContext();
        LastContext = new WeakReference(context);
        var globals = new ScriptContext(scope, request.Args, linked.Token);
        Console.SetOut(output);
        try
        {
            var factory = Factory(context, compiled);
            var task = (Task<object>)factory.Invoke(null, [new object?[] { globals, null }])!;

            // A script that does not look at its token is let go on a timeout: it is reported, and it may still run.
            var value = await task.WaitAsync(linked.Token).ConfigureAwait(false);
            var (json, text, page) = ScriptResults.Format(value, scope);
            return new BddRunnerScriptResult("passed", json, text, page, Kept(output), diagnostics, null, clock.ElapsedMilliseconds, Ran(globals));
        }
        catch (Exception exception) when (Unwrap(exception) is OperationCanceledException && linked.IsCancellationRequested)
        {
            var status = timeout.IsCancellationRequested && !cancellationToken.IsCancellationRequested ? "timedOut" : "canceled";
            var why = status == "timedOut" ? $"The script ran longer than {request.TimeoutSeconds:0} s." : "The script was canceled.";
            return new BddRunnerScriptResult(status, null, null, null, Kept(output), diagnostics, why, clock.ElapsedMilliseconds, Ran(globals));
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            var failure = Unwrap(exception);
            var message = failure is ScriptFailedException ? failure.Message : Describe(failure, request.Path);
            return new BddRunnerScriptResult("failed", null, null, null, Kept(output), diagnostics, message, clock.ElapsedMilliseconds, Ran(globals));
        }
        finally
        {
            Console.SetOut(console);
            context.Unload();
        }
    }

    // A script compilation's entry: Submission#0.<Factory>(object[] submissions), slot 0 the globals.
    private static MethodInfo Factory(AssemblyLoadContext context, ScriptCompilation compiled)
    {
        using var image = new MemoryStream([.. compiled.Image]);
        using var symbols = new MemoryStream([.. compiled.Symbols]);
        var assembly = context.LoadFromStream(image, symbols);
        return assembly.GetTypes()
                   .Select(type => type.GetMethod("<Factory>", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic))
                   .FirstOrDefault(method => method is not null)
               ?? throw new InvalidOperationException("The compiled script has no entry.");
    }

    private static IReadOnlyList<string>? Ran(ScriptContext globals) => globals.Steps.Count == 0 ? null : [.. globals.Steps];

    private static Exception Unwrap(Exception exception)
    {
        while (exception is TargetInvocationException or AggregateException && exception.InnerException is { } inner)
        {
            exception = inner;
        }

        return exception;
    }

    // The exception's type and message, and the script's line it came from (the script carries its symbols).
    private static string Describe(Exception exception, string? path)
    {
        var file = path is null ? ScriptCompiler.InlineName : Path.GetFullPath(path);
        var frame = new StackTrace(exception, fNeedFileInfo: true).GetFrames()
            .FirstOrDefault(each => each.GetFileName() is { } name && name.EndsWith(".csx", StringComparison.OrdinalIgnoreCase));
        var at = frame is null ? string.Empty : $" ({frame.GetFileName() ?? file}, line {frame.GetFileLineNumber()})";
        return $"{exception.GetType().Name}: {exception.Message}{at}";
    }

    private static string Kept(StringWriter output)
    {
        var text = output.ToString();
        return text.Length <= OutputKept ? text : string.Concat(text.AsSpan(0, OutputKept), $"{Environment.NewLine}… (output cut at {OutputKept / 1024} KB)");
    }

    // The script's own context, unloaded after its run. Its globals are this compiler's (which may sit in a context of
    // its own, beside a suite's other Roslyn); the rest is the runner's.
    private sealed class ScriptLoadContext() : AssemblyLoadContext("bruinet-script", isCollectible: true)
    {
        private static readonly Assembly Compiler = typeof(ScriptContext).Assembly;

        protected override Assembly? Load(AssemblyName assemblyName)
            => AssemblyName.ReferenceMatchesDefinition(assemblyName, Compiler.GetName()) ? Compiler : null;
    }

    private static IFormatProvider CultureInfo() => System.Globalization.CultureInfo.InvariantCulture;
}
