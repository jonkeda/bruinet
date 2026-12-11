using System.Diagnostics;
using System.Security;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Bruinet.WebForms.Starter;

/// <summary>
/// A copy of the app's source, set up and built: the source is never built or changed. In the copy's Web.config the
/// app settings asked for are changed (each must be there once), the database renamed where it is asked (<see cref="DatabaseName"/>), and the app bridge is put in; then its packages are
/// restored into the copy's own <c>packages</c> folder, where the projects' hint paths look whatever the machine's
/// NuGet settings say, it is built with an MSBuild that has the web application targets, and the bridge is built
/// and copied into the site's <c>bin</c>.
/// </summary>
internal static partial class Setup
{
    private const string VsWhere = @"C:\Program Files (x86)\Microsoft Visual Studio\Installer\vswhere.exe";
    private const string BridgeFile = "Bruinet.Bridge.SystemWeb.dll";

    public static async Task<int> RunAsync(Options options)
    {
        var source = options.Path("--source");
        var build = options.Path("--build");
        var solution = options.Path("--solution");
        var site = options.Path("--site");
        var bridgeFolder = options.Path("--bridge-folder");
        foreach (var inside in (string[])[solution, site])
        {
            if (!inside.StartsWith(build + System.IO.Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            {
                throw new StarterException($"{inside} is not in the build copy {build}: the source is never built.");
            }
        }

        if (!Directory.Exists(source))
        {
            throw new StarterException($"there is no source at {source}.");
        }

        if (Directory.Exists(build))
        {
            Remove(build);
        }

        Copy(source, build);
        var webConfig = System.IO.Path.Combine(site, "Web.config");
        var text = (await File.ReadAllTextAsync(webConfig).ConfigureAwait(false)).ReplaceLineEndings("\n");
        foreach (var setting in options.All("--app-setting"))
        {
            text = AppSetting(webConfig, text, Options.Pair("--app-setting", setting));
        }

        if (options.Maybe("--database") is { } database)
        {
            var (from, to) = Options.Pair("--database", database);
            text = DatabaseName.InWebConfig(webConfig, text, from, to);
            var scripts = DatabaseName.InScripts(build, from, to);
            Console.WriteLine($"The database is {to}, in the connection strings and in {scripts.Count} scripts' USE line.");
        }

        text = AddBridge(webConfig, text, options);
        await File.WriteAllTextAsync(webConfig, text.ReplaceLineEndings(Environment.NewLine), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false)).ConfigureAwait(false);

        Processes.Run("nuget", ["restore", solution, "-PackagesDirectory", System.IO.Path.Combine(build, "packages"), "-NonInteractive"]);
        Processes.Run(MsBuild(), [solution, "/p:Configuration=Debug", "/v:minimal", "/nologo", "/nodeReuse:false"]);
        var bridgeBin = System.IO.Path.Combine(bridgeFolder, "bin");
        Processes.Run("dotnet", ["build", options.Path("--bridge-project"), "-c", "Release", "--nologo", "-v", "q", "-clp:ErrorsOnly", "-o", bridgeBin]);
        File.Copy(System.IO.Path.Combine(bridgeBin, BridgeFile), System.IO.Path.Combine(site, "bin", BridgeFile), overwrite: true);
        Console.WriteLine($"Built in {build}, with the app bridge.");
        return 0;
    }

    // One app setting's value, where the Web.config has it exactly once.
    private static string AppSetting(string webConfig, string text, (string Name, string Value) setting)
    {
        var pattern = new Regex($"(<add key=\"{Regex.Escape(setting.Name)}\" value=\")[^\"]*(\" />)", RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));
        var count = pattern.Count(text);
        return count == 1
            ? pattern.Replace(text, found => found.Groups[1].Value + SecurityElement.Escape(setting.Value) + found.Groups[2].Value)
            : throw new StarterException($"{webConfig} has the setting {setting.Name} {count} times, not once.");
    }

    // The app bridge in the copy's Web.config: its module, first and without a precondition, so that it sees every
    // request, also one for an address the app does not have; and its seeds. It stays off unless the app is started
    // with BRUINET_BRIDGE=1.
    private static string AddBridge(string webConfig, string text, Options options)
    {
        const string Module = "<add name=\"BruinetBridge\" type=\"Bruinet.Bridges.SystemWeb.BridgeModule, Bruinet.Bridge.SystemWeb\" />";
        var seeds = options.All("--bridge-seed").Select(seed => Options.Pair("--bridge-seed", seed)).ToList();
        if (seeds.Count == 0)
        {
            throw new StarterException("--bridge-seed is missing: the bridge's reset needs a seed.");
        }

        var settings = new List<(string Key, string Value)> { ("seeds", string.Join(',', seeds.Select(seed => seed.Name))) };
        settings.AddRange(seeds.Select(seed => ($"seed:{seed.Name}", System.IO.Path.GetFullPath(seed.Value))));
        settings.Add(("connection", options.Text("--bridge-connection")));
        if (options.Maybe("--bridge-restart") is { } restart)
        {
            settings.Add(("restart", restart));
        }

        var added = string.Concat(settings.Select(setting => $"\n    <add key=\"bruinet:bridge:{setting.Key}\" value=\"{SecurityElement.Escape(setting.Value)}\" />"));
        var modules = Modules().Count(text);
        var appSettings = AppSettingsEnd().Count(text);
        if (modules == 0 || appSettings == 0)
        {
            throw new StarterException($"{webConfig} has no <modules> or <appSettings> to put the bridge in.");
        }

        text = Modules().Replace(text, found => $"{found.Groups[1].Value}\n      {Module}", 1);
        return AppSettingsEnd().Replace(text, found => added + found.Groups[1].Value, 1);
    }

    /// <summary>An MSBuild of a Visual Studio that has the web application targets, which a Web Forms project imports.</summary>
    private static string MsBuild()
    {
        if (!File.Exists(VsWhere))
        {
            throw new StarterException("vswhere is not found: install Visual Studio or its Build Tools.");
        }

        var found = Processes.Read(VsWhere, ["-all", "-prerelease", "-products", "*", "-format", "json"]);
        using var instances = JsonDocument.Parse(found);
        foreach (var instance in instances.RootElement.EnumerateArray())
        {
            var root = instance.GetProperty("installationPath").GetString()!;
            var exe = System.IO.Path.Combine(root, "MSBuild", "Current", "Bin", "MSBuild.exe");
            var visualStudio = System.IO.Path.Combine(root, "MSBuild", "Microsoft", "VisualStudio");
            if (File.Exists(exe) && Directory.Exists(visualStudio)
                && Directory.EnumerateDirectories(visualStudio, "v*").Any(version => File.Exists(System.IO.Path.Combine(version, "WebApplications", "Microsoft.WebApplication.targets"))))
            {
                return exe;
            }
        }

        throw new StarterException("no Visual Studio has MSBuild and the web application targets (the workload 'ASP.NET and web development').");
    }

    private static void Copy(string from, string to)
    {
        Directory.CreateDirectory(to);
        foreach (var file in Directory.EnumerateFiles(from))
        {
            File.Copy(file, System.IO.Path.Combine(to, System.IO.Path.GetFileName(file)));
        }

        foreach (var folder in Directory.EnumerateDirectories(from))
        {
            Copy(folder, System.IO.Path.Combine(to, System.IO.Path.GetFileName(folder)));
        }
    }

    // A folder and all in it, also a file marked read-only.
    private static void Remove(string folder)
    {
        foreach (var file in Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories))
        {
            File.SetAttributes(file, FileAttributes.Normal);
        }

        Directory.Delete(folder, recursive: true);
    }

    [GeneratedRegex("(<modules>)", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Modules();

    [GeneratedRegex("(\n  </appSettings>)", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex AppSettingsEnd();
}

/// <summary>The programs the starter runs.</summary>
internal static class Processes
{
    /// <summary>Runs a program to its end, its output passed on; fails when it fails.</summary>
    public static void Run(string program, IEnumerable<string> arguments)
    {
        using var process = Start(program, arguments, redirect: false, environment: null);
        process.WaitForExit();
        if (process.ExitCode != 0)
        {
            throw new StarterException($"{System.IO.Path.GetFileName(program)} failed (exit {process.ExitCode}).");
        }
    }

    /// <summary>Runs a program to its end and gives what it wrote.</summary>
    public static string Read(string program, IEnumerable<string> arguments)
    {
        using var process = Start(program, arguments, redirect: true, environment: null);
        var output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        return process.ExitCode == 0 ? output : throw new StarterException($"{System.IO.Path.GetFileName(program)} failed (exit {process.ExitCode}).");
    }

    /// <summary>Starts a program with no input; <paramref name="redirect"/> takes its output, or it is passed on.
    /// <paramref name="environment"/> changes its variables: a null value removes one.</summary>
    public static Process Start(string program, IEnumerable<string> arguments, bool redirect, IReadOnlyDictionary<string, string?>? environment)
    {
        var start = new ProcessStartInfo(program)
        {
            UseShellExecute = false,
            RedirectStandardInput = true,
            RedirectStandardOutput = redirect,
            RedirectStandardError = redirect,
        };
        foreach (var argument in arguments)
        {
            start.ArgumentList.Add(argument);
        }

        foreach (var (name, value) in environment ?? new Dictionary<string, string?>())
        {
            if (value is null)
            {
                start.Environment.Remove(name);
            }
            else
            {
                start.Environment[name] = value;
            }
        }

        Process process;
        try
        {
            process = Process.Start(start) ?? throw new StarterException($"{program} did not start.");
        }
        catch (System.ComponentModel.Win32Exception error)
        {
            throw new StarterException($"`{program}` could not be started: {error.Message} Is it on the path?");
        }

        process.StandardInput.Close();
        return process;
    }
}
