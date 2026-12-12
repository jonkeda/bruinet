namespace Bruinet.C4.Tests;

// A folder of its own for a test's workspace files, removed afterwards.
internal sealed class Folder : IDisposable
{
    private readonly string root = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "bruinet-c4-" + Guid.NewGuid().ToString("N"));

    public Folder() => Directory.CreateDirectory(root);

    public string Path(string name) => System.IO.Path.Combine(root, name);

    public void Write(string name, string text) => File.WriteAllText(Path(name), text);

    public void Dispose() => Directory.Delete(root, recursive: true);
}
