using System.Diagnostics.CodeAnalysis;
using System.Text;

namespace Bruinet.Uat.Scripts;

/// <summary>
/// The editor's stub of a script's globals (<c>bruinet script init</c>): a script that starts with <c>#load "_globals.csx"</c>
/// gets them completed in an editor that reads .csx, from the suite's build. All of it sits under
/// <c>#if !BRUINET_SCRIPT</c>: Bruinet, which defines the symbol, compiles it to nothing and gives the real globals.
/// </summary>
[Experimental("BRUINET010", UrlFormat = "https://github.com/jonkeda/bruinet/blob/main/docs/experimental.md#{0}")]
public static class ScriptStub
{
    /// <summary>The stub's file name, beside the scripts.</summary>
    public const string FileName = "_globals.csx";

    /// <summary>The stub's text.</summary>
    /// <param name="references">The suite's assemblies, relative to the stub's folder, for the editor's <c>#r</c>.</param>
    public static string Text(IEnumerable<string> references)
    {
        ArgumentNullException.ThrowIfNull(references);
        var text = new StringBuilder();
        text.Append("""
            // Written by `bruinet script init`: a script's globals, for an editor that reads .csx to complete them. Bruinet
            // compiles scripts with BRUINET_SCRIPT defined, which leaves all of this out. Write it again after the suite's
            // build moves.
            #if !BRUINET_SCRIPT

            """);
        foreach (var reference in references)
        {
            text.Append("#r \"").Append(reference.Replace('\\', '/')).Append("\"\n");
        }

        text.Append("""
            using System;
            using System.Collections.Generic;
            using System.IO;
            using System.Linq;
            using System.Threading;
            using System.Threading.Tasks;

            /// <summary>The suite's pages: open one, take the one that shows, or the current one.</summary>
            static ScriptPagesStub Pages => throw null!;

            /// <summary>The scenario's services (the suite's DI scope); null when the suite has none.</summary>
            static IServiceProvider? Services => null;

            /// <summary>The suite's fixture, for what its pages do not cover.</summary>
            static object? Fixture => null;

            /// <summary>The run's arguments, by key (--arg key=value).</summary>
            static IReadOnlyDictionary<string, string> Args => throw null!;

            /// <summary>Ends with the run's timeout, Ctrl+C or a cancel; pass it on to what waits.</summary>
            static CancellationToken CancellationToken => default;

            /// <summary>Ends the run as failed, to tell the person something. Not an assertion: a script is not a test.</summary>
            static void Fail(string why) => throw null!;

            /// <summary>Runs one Given or When phrase of the suite, or a callable step; never a Then.</summary>
            static void Step(string text, params object?[] values) { }

            /// <summary>Puts the app in a declared state, as a Given of it would.</summary>
            static void State(string state, params object?[] values) { }

            /// <summary>The suite's page objects.</summary>
            sealed class ScriptPagesStub
            {
                /// <summary>The suite's page object types.</summary>
                public IReadOnlyList<Type> Types => throw null!;

                /// <summary>The current page's object; null when no page is current.</summary>
                public object? Current => null;

                /// <summary>Opens a page as "I am on the ... page" does, waits until it is ready, and makes it current.</summary>
                public T Open<T>() where T : class => throw null!;

                /// <summary>A page object over what the app shows now, without opening it; it becomes current.</summary>
                public T Get<T>() where T : class => throw null!;
            }
            #endif

            """);
        return text.ToString().Replace("\r\n", "\n", StringComparison.Ordinal);
    }
}
