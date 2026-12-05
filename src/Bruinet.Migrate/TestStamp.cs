using System.Text.Json;

namespace Bruinet.Migrate;

// The stamp of a file of test results: the mark of the results and of every file the new app is built from, as
// they were when the tests ran. `bruinet migrate target-tests` runs the tests and writes it beside the results; a
// check computes both again. Results without it, or of other files, are no evidence.
internal static class TestStamp
{
    // The fields of the units table that say what the new app is built from: the folders, and what in them is no
    // input of the build (a build's own output, a file a run writes).
    public const string BuiltFromField = "Built from";

    public const string NotBuiltFromField = "Not built from";

    // What the new app is made of, as it is now, with more places beside it for a compare. `root`: the folder the
    // files are named from. `results`: the files of test results, which a run of the tests writes and which are no
    // code; they and their stamps are left out wherever they lie.
    public static Fingerprint Built(string root, IEnumerable<string> builtFrom, IEnumerable<string> notBuiltFrom, IEnumerable<string> results, IEnumerable<string>? beside = null)
        => Fingerprint.Of(root, [.. builtFrom, .. beside ?? []], [.. notBuiltFrom, .. results.SelectMany(file => new[] { file, FileOf(file) })]);

    public const string Suffix = ".stamp";

    public static string FileOf(string results) => results + Suffix;

    public static void Write(string results, Fingerprint built)
        => File.WriteAllText(FileOf(results), JsonSerializer.Serialize(new Stamp(Fingerprint.Mark(File.ReadAllBytes(results)), new SortedDictionary<string, string>(built.Files.ToDictionary(), StringComparer.Ordinal))) + "\n");

    // Why the results are not of the code as it is; null when they are. `now`: what the new app is built from, as
    // it is.
    public static string? NotOfThisCode(string results, Fingerprint now)
    {
        if (!File.Exists(FileOf(results)))
        {
            return "the test results have no stamp that says which code they are of (run the tests with bruinet migrate target-tests)";
        }

        Stamp? stamp;
        try
        {
            stamp = JsonSerializer.Deserialize<Stamp>(File.ReadAllText(FileOf(results)));
        }
        catch (JsonException)
        {
            stamp = null;
        }

        return stamp?.Results is null || stamp.Built is null ? "the stamp of the test results cannot be read"
            : stamp.Results != Fingerprint.Mark(File.ReadAllBytes(results)) ? "the test results were changed after they were stamped"
            : new Fingerprint(new Dictionary<string, string>(stamp.Built, StringComparer.Ordinal)).FirstChange(now)?.Replace("compared", "tested", StringComparison.Ordinal);
    }

    // Runs the target's own tests and stamps their results. The results of an earlier run are taken away first, so
    // they cannot stand in for this one's; a file that changed while the tests ran leaves no stamp.
    public static (int Exit, IReadOnlyList<string> Lines) Run(IReadOnlyList<string> results, Func<Fingerprint> built, Func<int> tests)
    {
        foreach (var file in results)
        {
            // In a folder that is not there yet there is nothing to take away.
            foreach (var old in new[] { file, FileOf(file) }.Where(File.Exists))
            {
                File.Delete(old);
            }
        }

        var before = built();
        var exit = tests();
        var lines = new List<string>();
        if (before.FirstChange(built()) is { } changed)
        {
            lines.Add($"No stamp: {changed.Replace("is not what was compared", "changed while the tests ran", StringComparison.Ordinal)}.");
            return (exit == 0 ? 1 : exit, lines);
        }

        foreach (var file in results)
        {
            if (File.Exists(file))
            {
                Write(file, before);
                lines.Add($"Stamped {file}: {before.Files.Count} files.");
            }
            else
            {
                lines.Add($"No stamp: the tests left no {file}.");
                exit = exit == 0 ? 1 : exit;
            }
        }

        return (exit, lines);
    }

    private sealed record Stamp(string? Results, IDictionary<string, string>? Built);
}
