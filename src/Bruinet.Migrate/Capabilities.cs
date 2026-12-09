using System.Text.RegularExpressions;

namespace Bruinet.Migrate;

// A capability, as the capabilities table names it: one thing a user or another system can do. Its id is its own, in
// the form of a spec's id; a spec of it takes that id. Units: what `Made of` names. Decision: the decision `Made of`
// names, for a capability that has no unit that answers requests. Module: the cell `Module`, where the row says it.
internal sealed record Capability(string Id, string Name, IReadOnlyList<string> Units, string? Decision, string? Module);

// A capability as `bruinet migrate capabilities propose` proposes it: the unit that answers requests, the units that go
// with it, and the spec that the unit's row names in `Described by`, where it names one.
internal sealed record ProposedCapability(string Answers, IReadOnlyList<string> With, string? Spec);

// The proposal: a capability for each unit that answers, and every other unit of the ledger in its place.
internal sealed record Proposal(
    IReadOnlyList<ProposedCapability> Capabilities,
    IReadOnlyList<string> Shared,
    IReadOnlyList<string> ReachedByNone,
    IReadOnlyList<LedgerUnit> Mechanical,
    int Out);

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

    // The table as it is first made. Mechanical units are set apart. Every unit that answers requests is a capability.
    // With it goes every other unit that it alone, among the units that answer, reaches through uses of code. What
    // several reach is shared. Then the other way: a unit that no unit that answers reaches, and whose uses, of code
    // or of an address, name units of one capability only beside shared and mechanical units, goes with that
    // capability: a form, which uses its route and is used by nothing. What is left is reached by none. Nothing is
    // joined and no id is given: that is an agent's work.
    public static Proposal Propose(IReadOnlyList<LedgerUnit> units, IReadOnlyDictionary<string, (string Comparison, string Decision)> ofKind, IReadOnlyDictionary<string, IReadOnlyList<string>>? filed, IReadOnlyDictionary<string, UnitRow>? rows = null)
    {
        var inScope = units.Where(unit => unit.Out is null).ToDictionary(unit => unit.Id, StringComparer.Ordinal);
        var mechanical = inScope.Values.Where(unit => Mechanical(unit, ofKind)).OrderBy(unit => unit.Id, StringComparer.Ordinal).ToList();
        var answering = inScope.Values.Where(unit => Answers(unit, ofKind, filed)).Select(unit => unit.Id).Order(StringComparer.Ordinal).ToList();
        var reach = answering.ToDictionary(id => id, id => Modules.Reach([id], inScope), StringComparer.Ordinal);

        // The capability of each unit that has one, by the unit that answers.
        var of = answering.ToDictionary(id => id, id => id, StringComparer.Ordinal);
        var shared = new HashSet<string>(StringComparer.Ordinal);
        var left = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var unit in inScope.Values.Where(unit => !of.ContainsKey(unit.Id) && !Mechanical(unit, ofKind)))
        {
            var reachedBy = answering.Where(id => reach[id].Contains(unit.Id)).ToList();
            if (reachedBy.Count == 1)
            {
                of[unit.Id] = reachedBy[0];
            }
            else if (reachedBy.Count > 1)
            {
                shared.Add(unit.Id);
            }
            else
            {
                left.Add(unit.Id);
            }
        }

        // The other way, a round at a time, so that the order of the units says nothing. First while a unit that is
        // left holds back the units that use it: it may still find its capability. Then with what is left counted as
        // shared, which it is.
        foreach (var strict in new[] { true, false })
        {
            for (var moved = true; moved;)
            {
                var round = new Dictionary<string, string>(StringComparer.Ordinal);
                foreach (var id in left)
                {
                    var used = inScope[id].Uses.Where(inScope.ContainsKey).ToList();
                    if (strict && used.Exists(left.Contains))
                    {
                        continue;
                    }

                    var named = used.Where(of.ContainsKey).Select(other => of[other]).Distinct(StringComparer.Ordinal).ToList();
                    if (named.Count == 1)
                    {
                        round[id] = named[0];
                    }
                }

                foreach (var (id, capability) in round)
                {
                    of[id] = capability;
                    left.Remove(id);
                }

                moved = round.Count > 0;
            }
        }

        return new Proposal(
            [.. answering.Select(id => new ProposedCapability(id, [.. of.Where(pair => pair.Value == id && pair.Key != id).Select(pair => pair.Key).Order(StringComparer.Ordinal)], rows?.GetValueOrDefault(id)?.DescribedBy.FirstOrDefault(TickCheck.IsSpecId)))],
            [.. shared.Order(StringComparer.Ordinal)],
            [.. left],
            mechanical,
            units.Count(unit => unit.Out is not null));
    }

    // What `bruinet migrate capabilities propose` prints: the rows in the table's form, the cell `Capability` empty,
    // with the spec each unit's row names beside it; then the other units by their place, and the sum.
    public static IReadOnlyList<string> Lines(Proposal proposal, int ledger)
    {
        static string Ids(IEnumerable<string> ids) => string.Join(", ", ids.Select(id => $"`{id}`"));
        var inCapabilities = proposal.Capabilities.Sum(capability => 1 + capability.With.Count);
        var lines = new List<string>
        {
            $"{Count(proposal.Capabilities.Count, "capability", "capabilities")} proposed, one for each unit that answers requests. Join what one spec describes, and give each an id and a name:",
            string.Empty,
            "| Capability | Name | Made of | Module | Described by |",
            "|---|---|---|---|---|",
        };
        lines.AddRange(proposal.Capabilities.Select(capability => $"| | | {Ids(capability.With.Prepend(capability.Answers))} | | {capability.Spec ?? string.Empty} |"));
        lines.Add(string.Empty);
        lines.Add($"Shared, reached by several ({proposal.Shared.Count}){(proposal.Shared.Count > 0 ? ": " + Ids(proposal.Shared) : string.Empty)}");
        lines.Add($"Reached by none: shared, unless the table says otherwise ({proposal.ReachedByNone.Count}){(proposal.ReachedByNone.Count > 0 ? ": " + Ids(proposal.ReachedByNone) : string.Empty)}");
        var kinds = proposal.Mechanical.GroupBy(unit => unit.Kind, StringComparer.Ordinal).OrderBy(group => group.Key, StringComparer.Ordinal).Select(group => string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{group.Count()} of the unit kind {group.Key}"));
        lines.Add($"Mechanical ({proposal.Mechanical.Count}){(proposal.Mechanical.Count > 0 ? ": " + string.Join(", ", kinds) : string.Empty)}");
        var sum = inCapabilities + proposal.Shared.Count + proposal.ReachedByNone.Count + proposal.Mechanical.Count + proposal.Out;
        lines.Add(string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{Count(inCapabilities, "unit", "units")} in capabilities, {proposal.Shared.Count} shared, {proposal.ReachedByNone.Count} reached by none, {proposal.Mechanical.Count} mechanical, {proposal.Out} out of scope: {sum} of the ledger's {ledger}."));
        return lines;
    }

    private static string Count(int count, string one, string many) => string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{count} {(count == 1 ? one : many)}");

    private static string Cell(IReadOnlyDictionary<string, string> row, string column) => row.GetValueOrDefault(column, string.Empty).Trim().Trim('`');

    [GeneratedRegex(@"^D-\d+$", RegexOptions.CultureInvariant)]
    private static partial Regex DecisionId();
}
