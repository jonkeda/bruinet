using Bruinet.C4.Scripting;

namespace Bruinet.C4.Dsl;

// How a workspace is read. Root: the folder outside which no file a workspace names is read (null: any folder), as
// the MCP tools keep their includes inside the solution folder. AllowCode: whether code a model names (a custom
// importer, a script, a plugin, a component finder) may run; only a person gives it, by a flag, never a model.
// Scripts: what runs a C# !script; without one a script is not run. Code: what reads the types for !components.
internal sealed record ReadOptions(string? Root = null, bool AllowCode = false, IScriptHost? Scripts = null, Components.ICodeReader? Code = null);
