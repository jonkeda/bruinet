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

// Where a unit in scope is: in a capability, shared, or mechanical. Every unit in scope is in one of the three.
internal enum PlaceKind
{
    // A unit of the capability whose `Made of` names it.
    Capability,

    // In no capability and no mechanical unit: it keeps its row in the units table and its five ticks.
    Shared,

    // It moves as it is and is proven by a comparison.
    Mechanical,
}

// The place of one unit; Capability is the id of its capability, for a unit that is in one.
internal sealed record UnitPlace(PlaceKind Kind, string? Capability = null);

// What the check of the capabilities table found. A note is no finding: it says what an agent may want to look at.
internal sealed record CapabilitiesChecked(IReadOnlyList<string> Findings, IReadOnlyList<string> Notes, string Sums);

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

    // The place of every unit in scope, worked out in this order: a mechanical unit, by its unit kind; a unit of the
    // capability that names it, the first where two do; every other unit is shared. Nothing declares "shared" here.
    public static IReadOnlyDictionary<string, UnitPlace> Places(IReadOnlyList<LedgerUnit> units, IReadOnlyList<Capability> capabilities, IReadOnlyDictionary<string, (string Comparison, string Decision)> ofKind)
    {
        var named = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var capability in capabilities)
        {
            foreach (var unit in capability.Units)
            {
                named.TryAdd(unit, capability.Id);
            }
        }

        return units.Where(unit => unit.Out is null).ToDictionary(
            unit => unit.Id,
            unit => Mechanical(unit, ofKind) ? new UnitPlace(PlaceKind.Mechanical) : named.TryGetValue(unit.Id, out var capability) ? new UnitPlace(PlaceKind.Capability, capability) : new UnitPlace(PlaceKind.Shared),
            StringComparer.Ordinal);
    }

    // The modules that take the units of a capability, by a unit's own id or else by its namespace; a unit that no
    // module takes does not count.
    public static IReadOnlyList<string> Takers(Capability capability, IReadOnlyList<Module> modules, IReadOnlyDictionary<string, LedgerUnit> byId)
    {
        string? Taker(LedgerUnit unit) => modules.FirstOrDefault(module => module.Takes.Contains(unit.Id, StringComparer.Ordinal))?.Name ?? modules.FirstOrDefault(module => module.Takes.Contains(unit.Parent, StringComparer.Ordinal))?.Name;
        var takers = capability.Units.Where(byId.ContainsKey).Select(unit => Taker(byId[unit])).Where(taker => taker is not null).Select(taker => taker!).ToHashSet(StringComparer.Ordinal);
        return [.. modules.Select(module => module.Name).Where(takers.Contains)];
    }

    // The one module a capability is in: the one its row names, or the one that takes its units; null when its row
    // names none and its units are taken by two modules or by none.
    public static string? ModuleOf(Capability capability, IReadOnlyList<Module> modules, IReadOnlyDictionary<string, LedgerUnit> byId)
        => capability.Module ?? (Takers(capability, modules, byId) is { Count: 1 } takers ? takers[0] : null);

    // What the table must hold once its form is right. `rows`: the units table by unit. `modules` and `shared`: the
    // modules' page, or each namespace a module where the record has none.
    public static CapabilitiesChecked Check(
        IReadOnlyList<LedgerUnit> units,
        IReadOnlyList<Capability> capabilities,
        IReadOnlyDictionary<string, (string Comparison, string Decision)> ofKind,
        IReadOnlyDictionary<string, IReadOnlyList<string>>? filed,
        IReadOnlyDictionary<string, UnitRow> rows,
        IReadOnlyList<Module> modules,
        IReadOnlyList<SharedRow> shared)
    {
        var findings = new List<string>();
        void Finding(string what) => findings.Add($"{FileName}: {what}");
        var inScope = units.Where(unit => unit.Out is null).OrderBy(unit => unit.Id, StringComparer.Ordinal).ToList();
        var byId = inScope.ToDictionary(unit => unit.Id, StringComparer.Ordinal);
        var places = Places(units, capabilities, ofKind);
        var declared = shared.Select(row => row.Unit).ToHashSet(StringComparer.Ordinal);

        // Rule 1: a unit is in one place.
        foreach (var capability in capabilities)
        {
            foreach (var twice in capability.Units.GroupBy(unit => unit, StringComparer.Ordinal).Where(group => group.Count() > 1))
            {
                Finding($"{twice.Key} is named twice in {capability.Id}.");
            }

            foreach (var unit in capability.Units.Distinct(StringComparer.Ordinal).Where(byId.ContainsKey))
            {
                if (capabilities.TakeWhile(other => other != capability).FirstOrDefault(other => other.Units.Contains(unit, StringComparer.Ordinal)) is { } first)
                {
                    Finding($"{unit} is in {first.Id} and in {capability.Id}: a unit is in one capability.");
                }

                if (Mechanical(byId[unit], ofKind))
                {
                    Finding($"{unit} is in {capability.Id}, and it is a mechanical unit (the unit kind {byId[unit].Kind}): it moves as it is and is in no capability.");
                }

                if (declared.Contains(unit))
                {
                    Finding($"{unit} is in {capability.Id}, and the shared table of the modules' page names it: a shared unit is in no capability.");
                }
            }
        }

        foreach (var unit in inScope.Where(unit => places[unit.Id].Kind == PlaceKind.Shared && Answers(unit, ofKind, filed)))
        {
            Finding($"{unit.Id} answers requests and is in no capability.");
        }

        // Rule 2: a capability has a unit that answers, or names the decision that says why not.
        foreach (var capability in capabilities.Where(capability => capability.Decision is null && capability.Units.Count > 0 && !capability.Units.Any(unit => byId.TryGetValue(unit, out var known) && Answers(known, ofKind, filed))))
        {
            Finding($"the capability {capability.Id} has no unit that answers requests, and its 'Made of' names no decision that says why.");
        }

        // Rule 3: a shared unit keeps its row in the units table, with what describes and proves it. A unit without a
        // row is a finding of the units table's own reader.
        foreach (var unit in inScope.Where(unit => places[unit.Id].Kind == PlaceKind.Shared && rows.ContainsKey(unit.Id)))
        {
            foreach (var column in new[] { ("Described by", rows[unit.Id].DescribedBy), ("Proven by", rows[unit.Id].ProvenBy) }.Where(column => column.Item2.Count == 0))
            {
                Finding($"the shared unit {unit.Id} names nothing in '{column.Item1}' of {TickCheck.UnitsFile}: a shared unit keeps what describes and proves it.");
            }
        }

        findings.AddRange(OneModule(capabilities, modules, byId, places).Concat(Agreement(capabilities, inScope, rows, places)).Select(what => $"{FileName}: {what}"));

        // A shared unit that the units of one capability alone reach may be that capability's: said, and held by nothing.
        var reach = capabilities.ToDictionary(capability => capability.Id, capability => Modules.Reach([.. capability.Units.Where(byId.ContainsKey)], byId), StringComparer.Ordinal);
        var notes = inScope.Where(unit => places[unit.Id].Kind == PlaceKind.Shared && !declared.Contains(unit.Id))
            .Select(unit => (Unit: unit.Id, By: capabilities.Where(capability => reach[capability.Id].Contains(unit.Id)).Select(capability => capability.Id).ToList()))
            .Where(found => found.By.Count == 1)
            .Select(found => $"`{found.Unit}` is reached by {found.By[0]} alone and is not in it.").ToList();

        // Rule 6: the sums.
        var inCapabilities = places.Values.Count(place => place.Kind == PlaceKind.Capability);
        var sharedCount = places.Values.Count(place => place.Kind == PlaceKind.Shared);
        var mechanical = places.Values.Count(place => place.Kind == PlaceKind.Mechanical);
        var outOfScope = units.Count - inScope.Count;
        var sums = string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{Count(capabilities.Count, "capability", "capabilities")} of {Count(inCapabilities, "unit", "units")}, {Count(sharedCount, "shared unit", "shared units")}, {Count(mechanical, "mechanical unit", "mechanical units")}, {outOfScope} out of scope: {inCapabilities + sharedCount + mechanical + outOfScope} of the ledger's {units.Count}.");
        return new CapabilitiesChecked(findings, notes, sums);
    }

    // Rule 7: a capability is in one module.
    private static List<string> OneModule(IReadOnlyList<Capability> capabilities, IReadOnlyList<Module> modules, Dictionary<string, LedgerUnit> byId, IReadOnlyDictionary<string, UnitPlace> places)
    {
        var found = new List<string>();
        var moduleOf = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var capability in capabilities.Where(capability => capability.Units.Count > 0))
        {
            if (ModuleOf(capability, modules, byId) is { } module)
            {
                moduleOf[capability.Id] = module;
            }
            else if (Takers(capability, modules, byId) is { Count: > 1 } takers)
            {
                found.Add($"the units of {capability.Id} are taken by {string.Join(" and ", takers)}, and its row names no module: name its module, or cut it in two.");
            }
            else
            {
                found.Add($"no module takes a unit of {capability.Id}, and its row names no module: name its module.");
            }
        }

        foreach (var module in modules)
        {
            foreach (var unit in module.Takes.Where(taken => places.TryGetValue(taken, out var place) && place.Capability is { } capability && moduleOf.TryGetValue(capability, out var other) && other != module.Name))
            {
                found.Add($"the module {module.Name} takes {unit}, and its capability {places[unit].Capability} is in {moduleOf[places[unit].Capability!]}.");
            }
        }

        return found;
    }

    // Rule 8: until a unit of a capability gives up `Described by`, a spec id in that cell is its capability's id.
    private static List<string> Agreement(IReadOnlyList<Capability> capabilities, List<LedgerUnit> inScope, IReadOnlyDictionary<string, UnitRow> rows, IReadOnlyDictionary<string, UnitPlace> places)
    {
        var found = new List<string>();
        var ids = capabilities.Select(capability => capability.Id).ToHashSet(StringComparer.Ordinal);
        foreach (var unit in inScope.Where(unit => rows.ContainsKey(unit.Id)))
        {
            foreach (var spec in rows[unit.Id].DescribedBy.Where(TickCheck.IsSpecId).Where(spec => spec != places[unit.Id].Capability))
            {
                if (ids.Contains(spec))
                {
                    found.Add($"{unit.Id} names {spec} in 'Described by' of {TickCheck.UnitsFile}, and is not in that capability.");
                }
                else if (places[unit.Id].Capability is { } own)
                {
                    found.Add($"{unit.Id} is in {own}, and names {spec} in 'Described by' of {TickCheck.UnitsFile}: a spec id in that cell is its capability's id.");
                }
            }
        }

        return found;
    }

    private static string Count(int count, string one, string many) => string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{count} {(count == 1 ? one : many)}");

    private static string Cell(IReadOnlyDictionary<string, string> row, string column) => row.GetValueOrDefault(column, string.Empty).Trim().Trim('`');

    [GeneratedRegex(@"^D-\d+$", RegexOptions.CultureInvariant)]
    private static partial Regex DecisionId();
}
