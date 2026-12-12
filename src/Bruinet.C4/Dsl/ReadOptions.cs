namespace Bruinet.C4.Dsl;

// How a workspace is read. Root: the folder outside which the files a workspace extends are not read (null: any
// folder), as the MCP tools keep their includes inside the solution folder.
internal sealed record ReadOptions(string? Root = null);
