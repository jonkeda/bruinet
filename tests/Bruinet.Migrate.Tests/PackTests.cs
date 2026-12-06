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

    // Half a minute: the proxy is asked through real sockets. It is every pack's, and knows no form of address.
    [PythonFact]
    public void The_proxys_own_tests_pass()
    {
        var tests = Path.Combine(Repository.Root, "packs", "_shared", "proxy", "tests");

        var (exit, output) = Python.Run(Repository.Root, "-m", "unittest", "discover", "-s", tests);

        Assert.True(exit == 0, output);
    }

    // Removal of the old app on a copy, every pack's: on a small git repository the test makes.
    [PythonFact]
    public void The_retire_tools_own_tests_pass()
    {
        var tests = Path.Combine(Repository.Root, "packs", "_shared", "retire", "tests");

        var (exit, output) = Python.Run(Repository.Root, "-m", "unittest", "discover", "-s", tests);

        Assert.True(exit == 0, output);
    }

    // Each pack's form of a route table's address: Flask's by case, ASP.NET's without.
    [PythonFact]
    public void The_Flask_form_of_addresses_passes_its_own_tests() => PackPythonTests("flask-to-axum", "proxy", "tests");

    [PythonFact]
    public void The_Web_Forms_form_of_addresses_passes_its_own_tests() => PackPythonTests("webforms-to-blazor", "proxy", "tests");

    private static void PackPythonTests(params string[] folder)
    {
        var tests = Path.Combine([Repository.Root, "packs", .. folder]);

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
            Assert.Equal(["app", "db", "orders"], read.Units.Select(unit => unit.Module).Distinct().Order(StringComparer.Ordinal));
            Assert.Equal(3, read.Units.Count(unit => unit.Kind == "route"));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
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
