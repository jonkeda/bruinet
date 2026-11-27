using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Emit;
using Microsoft.CodeAnalysis.Text;

namespace Bruinet.Uat.Scripts;

/// <summary>How bad a script's diagnostic is.</summary>
[Experimental("BRUINET010", UrlFormat = "https://github.com/jonkeda/bruinet/blob/main/docs/experimental.md#{0}")]
public enum ScriptSeverity
{
    /// <summary>The script still compiles.</summary>
    Warning,

    /// <summary>The script does not compile.</summary>
    Error,
}

/// <summary>One thing the compiler said about a script, at the line and column of the file it is in (1-based).</summary>
/// <param name="File">The script's file, a <c>#load</c>ed file, or <see cref="ScriptCompiler.InlineName"/>.</param>
/// <param name="Line">The line, from 1.</param>
/// <param name="Column">The column, from 1.</param>
/// <param name="Severity">Warning or error.</param>
/// <param name="Id">The compiler's id, e.g. CS0103.</param>
/// <param name="Message">What it says.</param>
[Experimental("BRUINET010", UrlFormat = "https://github.com/jonkeda/bruinet/blob/main/docs/experimental.md#{0}")]
public sealed record ScriptDiagnostic(string File, int Line, int Column, ScriptSeverity Severity, string Id, string Message)
{
    /// <summary>As the build writes one: <c>file(line,column): error CS0103: message</c>.</summary>
    public override string ToString() =>
        $"{File}({Line},{Column}): {(Severity == ScriptSeverity.Error ? "error" : "warning")} {Id}: {Message}";
}

/// <summary>A compiled script: its diagnostics and, when it compiled, its assembly and symbols to load and run.</summary>
/// <param name="Diagnostics">Errors and warnings, by file, line and column.</param>
/// <param name="Image">The assembly; empty when it did not compile.</param>
/// <param name="Symbols">Its portable PDB; empty when it did not compile.</param>
/// <param name="Globals">The globals type it was compiled with.</param>
[Experimental("BRUINET010", UrlFormat = "https://github.com/jonkeda/bruinet/blob/main/docs/experimental.md#{0}")]
public sealed record ScriptCompilation(IReadOnlyList<ScriptDiagnostic> Diagnostics, ImmutableArray<byte> Image, ImmutableArray<byte> Symbols, Type Globals)
{
    /// <summary>Whether it compiled: no errors (warnings do not stop a script).</summary>
    public bool Succeeded => !Image.IsDefaultOrEmpty;
}

/// <summary>
/// Compiles a C# script (<c>.csx</c>) against a suite's assemblies, with a globals type, as one script compilation:
/// <c>#load</c> of other scripts relative to the file, no <c>#r</c>, the last expression its result.
/// </summary>
[Experimental("BRUINET010", UrlFormat = "https://github.com/jonkeda/bruinet/blob/main/docs/experimental.md#{0}")]
public static class ScriptCompiler
{
    /// <summary>The file name diagnostics give for a script that has no file (inline code).</summary>
    public const string InlineName = "script.csx";

    /// <summary>Defined in every script Bruinet compiles: what an editor's stub declares (<see cref="ScriptStub"/>) is left out.</summary>
    public const string Symbol = "BRUINET_SCRIPT";

    /// <summary>The namespaces every script has without a <c>using</c>.</summary>
    public static IReadOnlyList<string> Imports { get; } =
    [
        "System",
        "System.Collections.Generic",
        "System.IO",
        "System.Linq",
        "System.Threading",
        "System.Threading.Tasks",
        "Bruinet.Uat.Scripts",
    ];

    /// <summary>Compiles a script.</summary>
    /// <param name="code">The script's text.</param>
    /// <param name="path">Its file, for diagnostics and <c>#load</c>; null for inline code (loads then go from the working folder).</param>
    /// <param name="references">What it compiles against.</param>
    /// <param name="globals">The globals type; <see cref="ScriptContext"/> when left out.</param>
    public static ScriptCompilation Compile(string code, string? path, ScriptReferences references, Type? globals = null)
    {
        ArgumentNullException.ThrowIfNull(code);
        ArgumentNullException.ThrowIfNull(references);
        globals ??= typeof(ScriptContext);
        var file = path is null ? InlineName : Path.GetFullPath(path);
        var folder = path is null ? Environment.CurrentDirectory : Path.GetDirectoryName(file)!;

        var tree = CSharpSyntaxTree.ParseText(
            SourceText.From(code, Encoding.UTF8),
            new CSharpParseOptions(LanguageVersion.Latest, kind: SourceCodeKind.Script, preprocessorSymbols: [Symbol]),
            file);
        var options = new CSharpCompilationOptions(
            OutputKind.DynamicallyLinkedLibrary,
            usings: Imports,
            nullableContextOptions: NullableContextOptions.Enable,
            optimizationLevel: OptimizationLevel.Debug,
            sourceReferenceResolver: new SourceFileResolver([], folder),
            // A script uses what the suite references, and nothing is restored: an #r resolves to what is referenced
            // already, and one in active code is refused below. The compiler reads #r in a region #if leaves out too,
            // and the editor's stub holds its #r there.
            metadataReferenceResolver: new NoReferences(MetadataReference.CreateFromFile(globals.Assembly.Location)));

        var compilation = CSharpCompilation.CreateScriptCompilation(
            $"bruinet-script-{Guid.NewGuid():N}",
            tree,
            [.. references.Metadata(), MetadataReference.CreateFromFile(globals.Assembly.Location)],
            options,
            previousScriptCompilation: null,
            returnType: typeof(object),
            globalsType: globals);

        using var image = new MemoryStream();
        using var symbols = new MemoryStream();
        var emitted = compilation.Emit(image, symbols, options: new EmitOptions(debugInformationFormat: DebugInformationFormat.PortablePdb));
        var refused = compilation.SyntaxTrees
            .SelectMany(each => each.GetCompilationUnitRoot().GetReferenceDirectives())
            .Where(directive => directive.IsActive)
            .Select(directive => directive.GetLocation().GetMappedLineSpan())
            .Select(span => new ScriptDiagnostic(span.Path is { Length: > 0 } at ? at : file, span.StartLinePosition.Line + 1, span.StartLinePosition.Character + 1, ScriptSeverity.Error, "BRUINET100",
                "A script has no #r: it uses what the suite references, so add the reference to the suite's project."))
            .ToList();
        var diagnostics = emitted.Diagnostics
            .Where(diagnostic => diagnostic.Severity is DiagnosticSeverity.Error or DiagnosticSeverity.Warning)
            .Select(diagnostic => Describe(diagnostic, file))
            .Concat(refused)
            .OrderBy(diagnostic => diagnostic.File, StringComparer.Ordinal)
            .ThenBy(diagnostic => diagnostic.Line)
            .ThenBy(diagnostic => diagnostic.Column)
            .ToList();

        return emitted.Success && refused.Count == 0
            ? new ScriptCompilation(diagnostics, [.. image.ToArray()], [.. symbols.ToArray()], globals)
            : new ScriptCompilation(diagnostics, [], [], globals);
    }

    // Every #r resolves to a reference the script has already, so the compiler adds nothing.
    private sealed class NoReferences(PortableExecutableReference already) : MetadataReferenceResolver
    {
        public override ImmutableArray<PortableExecutableReference> ResolveReference(string reference, string? baseFilePath, MetadataReferenceProperties properties)
            => [already];

        public override bool Equals(object? other) => ReferenceEquals(this, other);

        public override int GetHashCode() => already.GetHashCode();
    }

    private static ScriptDiagnostic Describe(Diagnostic diagnostic, string file)
    {
        var span = diagnostic.Location.GetMappedLineSpan();
        return new ScriptDiagnostic(
            span.IsValid && !string.IsNullOrEmpty(span.Path) ? span.Path : file,
            span.IsValid ? span.StartLinePosition.Line + 1 : 1,
            span.IsValid ? span.StartLinePosition.Character + 1 : 1,
            diagnostic.Severity == DiagnosticSeverity.Error ? ScriptSeverity.Error : ScriptSeverity.Warning,
            diagnostic.Id,
            diagnostic.GetMessage(CultureInfo.InvariantCulture));
    }
}
