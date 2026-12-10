using System.Diagnostics;

namespace Bruinet.Migrate.Tests;

/// <summary>
/// A pack holds code in other languages than Bruinet's own: a reader is written in what reads its language best.
/// Bruinet's test run runs a pack's own tests with that language's tool, and skips them with the reason where the
/// tool is not installed.
/// </summary>
public sealed class PackTests
{
    [PythonFact]
    public void The_Flask_readers_own_tests_pass()
    {
        var tests = Path.Combine(Repository.Root, "packs", "flask-to-axum", "reader", "tests");

        var (exit, output) = Python.Run(Repository.Root, "-m", "unittest", "discover", "-s", tests);

        Assert.True(exit == 0, output);
    }

    [PythonFact]
    public void The_Flask_bridge_parts_own_tests_pass()
    {
        var tests = Path.Combine(Repository.Root, "packs", "flask-to-axum", "bridges", "flask", "tests");

        var (exit, output) = Python.Run(Repository.Root, "-m", "unittest", "discover", "-s", tests);

        Assert.True(exit == 0, output);
    }

    // The first run builds axum, which takes a minute or two.
    [CargoFact]
    public void The_axum_bridge_parts_own_tests_pass()
    {
        var crate = Path.Combine(Repository.Root, "packs", "flask-to-axum", "bridges", "axum");

        var (exit, output) = Cargo.Run(crate, "test", "--quiet");

        Assert.True(exit == 0, output);
    }

    [PythonFact]
    public void The_Flask_readers_inventory_passes_Bruinets_own_check()
    {
        var folder = Directory.CreateTempSubdirectory("bruinet-pack").FullName;
        try
        {
            var inventory = Path.Combine(folder, "inventory.json");
            var app = Path.Combine(Repository.Root, "packs", "flask-to-axum", "reader", "tests", "app");

            var (exit, output) = Python.Run(Repository.Root, Path.Combine(Repository.Root, "packs", "flask-to-axum", "reader", "flask_reader.py"), "--root", app, "--out", inventory);

            Assert.True(exit == 0, output);
            var read = InventoryFile.Read(inventory);
            Assert.Empty(InventoryFile.Check(read, app));
            Assert.Equal(["app", "db", "orders"], read.Units.Select(unit => unit.Namespace).Distinct().Order(StringComparer.Ordinal));
            Assert.Equal(InventoryFile.Format, read.Format);
            Assert.Equal(3, read.Units.Count(unit => unit.Kind == "route"));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }
}

/// <summary>
/// Bruinet is .NET (AD-060): Python only in a pack whose old technology is Python, where the pack meets its source
/// (today packs/flask-to-axum), and in Bruinet's notes (.my), which are not its code. A test that needs Python is one of
/// such a pack's.
/// </summary>
public sealed class PythonPlaceTests
{
    private static readonly string[] Allowed = [Path.Combine("packs", "flask-to-axum"), ".my"];

    [Fact]
    public void No_Python_file_is_outside_a_Python_pack_and_the_notes()
    {
        var found = Files(Repository.Root)
            .Where(file => file.EndsWith(".py", StringComparison.OrdinalIgnoreCase))
            .Select(file => Path.GetRelativePath(Repository.Root, file))
            .Where(file => !Allowed.Any(place => file.StartsWith(place + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)))
            .ToList();

        Assert.True(found.Count == 0, "Python outside packs/flask-to-axum and .my: " + string.Join(", ", found));
    }

    [Fact]
    public void A_test_that_needs_Python_is_one_of_the_Flask_pack()
    {
        var strays = new List<string>();
        foreach (var file in Files(Repository.Root).Where(file => file.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)))
        {
            var text = File.ReadAllText(file).Replace("\r\n", "\n", StringComparison.Ordinal);
            var parts = text.Split("\n    [PythonFact]\n");
            // Each test that follows the attribute, to the next member's attribute or the end of its class.
            foreach (var part in parts.Skip(1))
            {
                var end = new[] { part.IndexOf("\n    [", StringComparison.Ordinal), part.IndexOf("\n}", StringComparison.Ordinal) }.Where(at => at >= 0).DefaultIfEmpty(part.Length).Min();
                var test = part[..end];
                if (!test.Contains("\"flask-to-axum\"", StringComparison.Ordinal))
                {
                    strays.Add($"{Path.GetRelativePath(Repository.Root, file)}: {test.Trim().Split('\n')[0]}");
                }
            }
        }

        Assert.True(strays.Count == 0, "[PythonFact] on a test that is not the Flask pack's: " + string.Join("; ", strays));
    }

    // Every file of Bruinet, but git's own.
    private static IEnumerable<string> Files(string folder)
    {
        var waiting = new Stack<string>([folder]);
        while (waiting.TryPop(out var at))
        {
            foreach (var file in Directory.EnumerateFiles(at))
            {
                yield return file;
            }

            foreach (var sub in Directory.EnumerateDirectories(at).Where(sub => Path.GetFileName(sub) != ".git"))
            {
                waiting.Push(sub);
            }
        }
    }
}

/// <summary>A test that needs Python: skipped with the reason where there is none.</summary>
public sealed class PythonFactAttribute : FactAttribute
{
    public PythonFactAttribute()
    {
        if (Python.Missing is { } why)
        {
            Skip = why;
        }
    }
}

/// <summary>A test that needs Rust's cargo: skipped with the reason where there is none.</summary>
public sealed class CargoFactAttribute : FactAttribute
{
    public CargoFactAttribute()
    {
        if (Cargo.Missing is { } why)
        {
            Skip = why;
        }
    }
}

internal static class Cargo
{
    private static readonly Lazy<string?> Why = new(() =>
    {
        try
        {
            var (exit, output) = Run(Path.GetTempPath(), "--version");
            return exit == 0 ? null : $"'cargo --version' answered {exit}: {output}";
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return "No 'cargo' on the path: a pack's Rust tests need the Rust toolchain.";
        }
    });

    public static string? Missing => Why.Value;

    public static (int Exit, string Output) Run(string folder, params string[] arguments) => Python.Run("cargo", folder, arguments);
}

internal static class Python
{
    private static readonly Lazy<string?> Why = new(() =>
    {
        try
        {
            var (exit, output) = Run(Path.GetTempPath(), "--version");
            return exit == 0 ? null : $"'{Command} --version' answered {exit}: {output}";
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return $"No '{Command}' on the path: a pack's Python tests need Python 3.10 or later (BRUINET_PYTHON names another command).";
        }
    });

    public static string Command => Environment.GetEnvironmentVariable("BRUINET_PYTHON") is { Length: > 0 } named ? named : "python";

    public static string? Missing => Why.Value;

    public static (int Exit, string Output) Run(string folder, params string[] arguments) => Run(Command, folder, arguments);

    // Any tool of another language, run to its end with what it wrote.
    public static (int Exit, string Output) Run(string command, string folder, string[] arguments)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = command,
            WorkingDirectory = folder,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };
        foreach (var argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        using var process = Process.Start(startInfo) ?? throw new InvalidOperationException($"Could not start {command}.");
        var error = process.StandardError.ReadToEndAsync();
        var output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        return (process.ExitCode, output + error.Result);
    }
}

internal static class Repository
{
    public static string Root { get; } = Find();

    private static string Find()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            if (File.Exists(Path.Combine(folder.FullName, "Bruinet.sln")))
            {
                return folder.FullName;
            }
        }

        throw new DirectoryNotFoundException($"No Bruinet.sln above {AppContext.BaseDirectory}.");
    }
}
