using System.Text.RegularExpressions;

namespace Bruinet.Migrate;

// A capability, as the capabilities table names it: one thing a user or another system can do. Its id is its own, in
// the form of a spec's id; a spec of it takes that id. Units: what `Made of` names. Decision: the decision `Made of`
// names, for a capability that has no unit that answers requests. Module: the cell `Module`, where the row says it.
internal sealed record Capability(string Id, string Name, IReadOnlyList<string> Units, string? Decision, string? Module);

// The capabilities table (020-architecture/096-Capabilities.md): one table for the record, a row per capability.
// Written by an agent; the reader says what is wrong with its form.
internal static partial class Capabilities
{
    public const string FileName = "096-Capabilities.md";
    public const string Place = "020-architecture/" + FileName;

    // The table, found by its columns, and what is wrong with its rows. `modules`: the names a row's cell `Module` may
    // hold: the modules of the modules' page, or the namespaces where the record has no such page.
    public static (IReadOnlyList<Capability> Rows, IReadOnlyList<string> Findings) Read(string path, IReadOnlyList<LedgerUnit> units, IReadOnlyList<Decision> decisions, IReadOnlyCollection<string> modules)
    {
        var findings = new List<string>();
        void Finding(string what) => findings.Add($"{Path.GetFileName(path)}: {what}");
        var table = MarkdownFile.Tables(File.ReadAllText(path)).FirstOrDefault(found => found.Count > 0 && found[0].ContainsKey("Capability") && found[0].ContainsKey("Name") && found[0].ContainsKey("Made of"));
        if (table is null)
        {
            Finding("it holds no table with the columns Capability, Name and Made of.");
            return ([], findings);
        }

        var byId = units.ToDictionary(unit => unit.Id, StringComparer.Ordinal);
        var rows = new List<Capability>();
        foreach (var row in table)
        {
            var id = Cell(row, "Capability");
            if (id.Length == 0)
            {
                Finding("a row names no capability.");
                continue;
            }

            if (!TickCheck.IsSpecId(id))
            {
                Finding($"'{id}' has not the form of a capability's id: letters, a dot and a number, as a spec's id (`CAT.05`).");
                continue;
            }

            if (rows.Exists(known => known.Id == id))
            {
                Finding($"the capability {id} has two rows.");
                continue;
            }

            var name = Cell(row, "Name");
            if (name.Length == 0)
            {
                Finding($"the capability {id} has no name.");
            }

            var made = new List<string>();
            string? decision = null;
            var named = Cell(row, "Made of").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(entry => entry.Trim('`')).Where(entry => entry.Length > 0).ToList();
            if (named.Count == 0)
            {
                Finding($"the capability {id} is made of nothing.");
            }

            foreach (var entry in named)
            {
                if (DecisionId().IsMatch(entry))
                {
                    if (decisions.FirstOrDefault(known => known.Id == entry) is not { } record)
                    {
                        Finding($"the capability {id} names the decision {entry}, and there is no such decision.");
                    }
                    else if (record.Status != DecisionFiles.Decided)
                    {
                        Finding($"the capability {id} names the decision {entry}, and that decision is '{record.Status}'.");
                    }
                    else
                    {
                        decision ??= entry;
                    }
                }
                else if (!byId.TryGetValue(entry, out var unit))
                {
                    Finding($"the capability {id} names '{entry}' in 'Made of', which is no unit of the ledger and no decision.");
                }
                else if (unit.Out is not null)
                {
                    Finding($"the capability {id} names {entry}, which is out of scope by {unit.Out}.");
                }
                else
                {
                    made.Add(entry);
                }
            }

            var module = Cell(row, "Module") is { Length: > 0 } cell and not ("—" or "-") ? cell : null;
            if (module is not null && !modules.Contains(module))
            {
                Finding($"the capability {id} names the module '{module}', which is no module.");
                module = null;
            }

            rows.Add(new Capability(id, name, made, decision, module));
        }

        return (rows, findings);
    }

    // The one unit kind Bruinet knows by name here: a file the app serves as it is. `compare-static` takes it.
    public const string StaticKind = "static";

    // A mechanical unit moves as it is and is proven by a comparison of both apps: a unit of the unit kind `static`, or
    // of a unit kind that a decision that stands names a comparison for (`ofKind`, from Comparisons.Of).
    public static bool Mechanical(LedgerUnit unit, IReadOnlyDictionary<string, (string Comparison, string Decision)> ofKind)
        => unit.Kind == StaticKind || ofKind.ContainsKey(unit.Kind);

    // A unit answers requests when it is in scope, is no mechanical unit, and the inventory gives it an address or the
    // table of requests files a request under it (`filed`: by unit, its requests; null without a table).
    public static bool Answers(LedgerUnit unit, IReadOnlyDictionary<string, (string Comparison, string Decision)> ofKind, IReadOnlyDictionary<string, IReadOnlyList<string>>? filed)
        => unit.Out is null && !Mechanical(unit, ofKind) && (unit.At is { Count: > 0 } || filed?.GetValueOrDefault(unit.Id) is { Count: > 0 });

    // A reader that cannot tell where a unit answers leaves `at` out. When it does so for every unit, nothing says
    // which units answer but the table of requests: a finding of the proposal.
    public static string? NoAddresses(IReadOnlyList<LedgerUnit> units)
        => units.Count > 0 && units.All(unit => unit.At is null)
            ? "the ledger gives no unit an address (`at`): the reader does not say where units answer. Read the old code again with a reader that says it, and open the migration again."
            : null;

    private static string Cell(IReadOnlyDictionary<string, string> row, string column) => row.GetValueOrDefault(column, string.Empty).Trim().Trim('`');

    [GeneratedRegex(@"^D-\d+$", RegexOptions.CultureInvariant)]
    private static partial Regex DecisionId();
}
