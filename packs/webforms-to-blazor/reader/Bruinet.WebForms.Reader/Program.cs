using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Bruinet.WebForms.Reader;

/// <summary>
/// <c>webforms-reader read --root &lt;source&gt; --out &lt;inventory.json&gt; [--name &lt;root as written&gt;] [--commit &lt;sha&gt;]</c><br/>
/// <c>webforms-reader verify --inventory &lt;inventory.json&gt; --base-url &lt;http://localhost:port&gt;</c>
/// </summary>
internal static class Program
{
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    public static async Task<int> Main(string[] args)
    {
        var options = new Dictionary<string, string>(StringComparer.Ordinal);
        for (var i = 1; i + 1 < args.Length; i += 2)
        {
            options[args[i]] = args[i + 1];
        }

        try
        {
            return args.FirstOrDefault() switch
            {
                "read" when options.ContainsKey("--root") && options.ContainsKey("--out") => ReadCommand(options),
                "verify" when options.ContainsKey("--inventory") && options.ContainsKey("--base-url") => await VerifyCommandAsync(options),
                _ => Usage(),
            };
        }
        catch (ReaderException error)
        {
            await Console.Error.WriteLineAsync(error.Message);
            return 2;
        }
    }

    private static int ReadCommand(Dictionary<string, string> options)
    {
        var root = options["--root"];
        var name = options.GetValueOrDefault("--name") ?? Path.GetRelativePath(Environment.CurrentDirectory, root).Replace('\\', '/');
        var inventory = WebFormsReader.Read(root, name, options.GetValueOrDefault("--commit"), IisRules.Load());
        File.WriteAllText(options["--out"], inventory.ToJsonString(Json) + "\n");
        var warnings = inventory["warnings"]!.AsArray();
        foreach (var warning in warnings)
        {
            Console.WriteLine($"warning: {warning}");
        }

        Console.WriteLine($"{inventory["units"]!.AsArray().Count} units, {warnings.Count} warnings: {options["--out"]}");
        return 0;
    }

    private static async Task<int> VerifyCommandAsync(Dictionary<string, string> options)
    {
        var inventory = JsonNode.Parse(await File.ReadAllTextAsync(options["--inventory"]))!.AsObject();
        var problems = await Verifier.VerifyAsync(inventory, new Uri(options["--base-url"]), Console.Out);
        foreach (var problem in problems)
        {
            Console.WriteLine($"problem: {problem}");
        }

        Console.WriteLine(problems.Count == 0 ? "The app answers at every unit's address, and at no other address its pages link to." : $"{problems.Count} problems");
        return problems.Count == 0 ? 0 : 1;
    }

    private static int Usage()
    {
        Console.Error.WriteLine("webforms-reader read --root <source> --out <inventory.json> [--name <root as written>] [--commit <sha>]");
        Console.Error.WriteLine("webforms-reader verify --inventory <inventory.json> --base-url <http://localhost:port>");
        return 2;
    }
}
