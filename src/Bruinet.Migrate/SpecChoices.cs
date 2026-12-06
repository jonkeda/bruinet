using System.Text.RegularExpressions;
using Bruinet.Spec.Format;

namespace Bruinet.Migrate;

// A spec's Choices name by id the records that hold their evidence (AD-063): a decision (D-024), a known difference
// (KD-03), a transform rule (T-005) of the migration, or a decision of Bruinet's (AD-041). An id that names none of
// them is a finding of the spec's format.
internal static partial class SpecChoices
{
    // The ids in a spec's Choices, each once, with the line it is first on.
    public static IReadOnlyList<(int Line, string Id)> Ids(string spec)
    {
        if (SpecReader.Read(spec).Section("Choices") is not { } choices)
        {
            return [];
        }

        return [.. choices.Body
            .SelectMany(line => RecordId().Matches(line.Text).Select(match => (line.Number, match.Value)))
            .DistinctBy(found => found.Value, StringComparer.Ordinal)];
    }

    // A finding per id in the spec's Choices that names no record; an AD id is not checked when Bruinet's decisions
    // are not known (null).
    public static IReadOnlyList<string> Findings(string name, string spec, IReadOnlySet<string> records, IReadOnlySet<string>? bruinet)
    {
        ArgumentNullException.ThrowIfNull(records);
        List<string> findings = [];
        foreach (var (line, id) in Ids(spec))
        {
            var known = id.StartsWith("AD-", StringComparison.Ordinal) ? bruinet is null || bruinet.Contains(id) : records.Contains(id);
            if (!known)
            {
                findings.Add($"{name}:{line}: its Choices name {id}, which is no record of the migration{(id.StartsWith("AD-", StringComparison.Ordinal) ? " or of Bruinet" : string.Empty)}; a choice names the decision or the known difference that holds its evidence (AD-063).");
            }
        }

        return findings;
    }

    // Bruinet's decisions (.docs/decisions/ad-063-….md), from the first folder at or above the migration that holds
    // them, itself or as a submodule named bruinet; null when there is none.
    public static IReadOnlySet<string>? BruinetDecisions(string root)
    {
        for (var folder = new DirectoryInfo(root); folder is not null; folder = folder.Parent)
        {
            foreach (var place in new[] { Path.Combine(folder.FullName, ".docs", "decisions"), Path.Combine(folder.FullName, "bruinet", ".docs", "decisions") })
            {
                if (Directory.Exists(place))
                {
                    return Directory.GetFiles(place, "ad-*.md")
                        .Select(file => AdFile().Match(Path.GetFileName(file)))
                        .Where(match => match.Success)
                        .Select(match => "AD-" + match.Groups[1].Value)
                        .ToHashSet(StringComparer.Ordinal);
                }
            }
        }

        return null;
    }

    [GeneratedRegex(@"\b(?:AD|KD|D|T)-\d+\b")]
    private static partial Regex RecordId();

    [GeneratedRegex(@"^ad-(\d+)-", RegexOptions.IgnoreCase)]
    private static partial Regex AdFile();
}
