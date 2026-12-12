using Bruinet.C4.Models;

namespace Bruinet.C4.Scripting;

// Ported from com.structurizr.dsl.ScriptDslContext, StructurizrDslPlugin and StructurizrDslPluginContext (Structurizr,
// Apache 2.0), modified: scripts are C#, run by a host the caller gives, and only when the person allowed code.

// What a !script sees, as upstream's bindings: the workspace, and the element, relationship or view whose block it is
// in, with the parameters of an external script.
public sealed class StructurizrScriptContext(
    Workspace workspace,
    Element? element,
    Relationship? relationship,
    View? view,
    IReadOnlyDictionary<string, string> parameters,
    string dslFile)
{
    public Workspace Workspace { get; } = workspace;

    public Element? Element { get; } = element;

    public Relationship? Relationship { get; } = relationship;

    public View? View { get; } = view;

    public IReadOnlyDictionary<string, string> Parameters { get; } = parameters;

    public string DslFile { get; } = dslFile;
}

// Runs a C# script: code, from the file at path when it has one, with the context as its globals. A script that does
// not compile or that throws throws a ScriptException with what went wrong.
public interface IScriptHost
{
    void Run(string code, string? path, StructurizrScriptContext context);
}

public sealed class ScriptException(string message) : Exception(message);

// A !plugin: a .NET type with a constructor without parameters, run with the workspace read so far.
public interface IStructurizrDslPlugin
{
    void Run(StructurizrDslPluginContext context);
}

public sealed class StructurizrDslPluginContext(string dslFile, Workspace workspace, IReadOnlyDictionary<string, string> parameters)
{
    public string DslFile { get; } = dslFile;

    public Workspace Workspace { get; } = workspace;

    public string? GetParameter(string name) => parameters.GetValueOrDefault(name);

    public string GetParameter(string name, string defaultValue) =>
        string.IsNullOrEmpty(parameters.GetValueOrDefault(name)) ? defaultValue : parameters[name];
}
