using System.Globalization;

namespace Bruinet.Migrate;

// A use of one module by another, or of one namespace by another, with the pair of units that shows it. AddressOnly: the unit names the other's
// address (a link, a redirect, a form's target) and runs none of its code.
internal sealed record ModuleEdge(string From, string To, bool AddressOnly, string Unit, string Used);

// A module, as the migration's document names it: the namespaces and the units it takes.
internal sealed record Module(string Name, IReadOnlyList<string> Takes)
{
    // The units the row names as proven later, with a later module (the column "Proven later").
    public IReadOnlyList<string> ProvenLater { get; init; } = [];

    // The area the row names (the column "Area"): a part of the system that users name. Null when it names none.
    public string? Area { get; init; }
}

// A row of the document's shared units: the unit, and the module it goes with when the row says one.
internal sealed record SharedRow(string Unit, string? GoesWith, string Contract = "");

// A unit that more than one module reaches, or that the document says is shared.
internal sealed record SharedUnit(string Unit, IReadOnlyList<string> ReachedBy, string? GoesWith, bool Declared, string Contract = "");

// What a verdict on a module reads beside the ledger: the rows of the units table, the decisions, and by loop
// module the contracts fixed with it that name nothing a check can find yet.
internal sealed record ModuleContext(IReadOnlyDictionary<string, UnitRow> Rows, IReadOnlyList<Decision> Decisions, IReadOnlyDictionary<string, IReadOnlyList<string>> Unheld)
{
    public static ModuleContext None { get; } = new(new Dictionary<string, UnitRow>(), [], new Dictionary<string, IReadOnlyList<string>>());
}

// Whether a module is Built and Proven, why not, and the units of it that are proven with a later one.
internal sealed record ModuleVerdict(bool Holds, IReadOnlyList<string> Why, IReadOnlyList<string> Later);

// Every unit in scope in its place: a module's own, shared, or in no module.
internal sealed record ModuleMap(
    bool FromDocument,
    IReadOnlyList<string> Names,
    IReadOnlyDictionary<string, string> Own,
    IReadOnlyList<SharedUnit> Shared,
    IReadOnlyList<string> Apart,
    IReadOnlyList<ModuleEdge> Edges,
    bool KindsSaid)
{
    // The file the modules were read from: the document's name, or its old one.
    public string Document { get; init; } = Modules.FileName;

    // What the document says twice, and which place wins.
    public IReadOnlyList<string> Notes { get; init; } = [];

    // By module: the units its row names as proven later, with a later module.
    public IReadOnlyDictionary<string, IReadOnlyList<string>> ProvenLater { get; init; } = new Dictionary<string, IReadOnlyList<string>>();

    // By unit: the capability whose `Made of` names it, where the record has a capabilities table.
    public IReadOnlyDictionary<string, string> Capability { get; init; } = new Dictionary<string, string>();

    // By capability: the one module it is in; a capability whose module is not said is not here.
    public IReadOnlyDictionary<string, string> CapabilityModule { get; init; } = new Dictionary<string, string>();

    // By module: the area its row names; a module whose row names none is not here.
    public IReadOnlyDictionary<string, string> Areas { get; init; } = new Dictionary<string, string>();

    // The areas, in the order in which the modules' page first names them.
    public IReadOnlyList<string> AreaNames => [.. Names.Where(Areas.ContainsKey).Select(name => Areas[name]).Distinct(StringComparer.Ordinal)];

    // The first module, in the order of the table, that reaches a shared unit; null when none does.
    public string? First(SharedUnit unit) => Names.FirstOrDefault(name => unit.ReachedBy.Contains(name, StringComparer.Ordinal));

    // The module a unit goes with; null for a shared unit without one and a unit in no module.
    public string? GoesWith(string unit) => Own.GetValueOrDefault(unit) ?? Shared.FirstOrDefault(shared => shared.Unit == unit)?.GoesWith;

    // The units that go with a module: its own, and the shared units the document gives it.
    public IReadOnlyList<string> UnitsOf(string module)
        => [.. Own.Where(pair => pair.Value == module).Select(pair => pair.Key).Concat(Shared.Where(unit => unit.GoesWith == module).Select(unit => unit.Unit)).Order(StringComparer.Ordinal)];

    // The shared units a module needs: those it reaches, and those that go with it.
    public IReadOnlyList<SharedUnit> Needs(string module)
        => [.. Shared.Where(unit => unit.GoesWith == module || unit.ReachedBy.Contains(module, StringComparer.Ordinal))];
}

// The modules (020-architecture/095-Modules.md), what each uses of the others, and the shared units.
// Without the document every namespace is a module. Nothing here is written by hand but the document:
// what a module uses, what it reaches and what is shared are worked out from the units' `uses`.
internal static class Modules
{
    public const string FileName = "095-Modules.md";
    public const string Place = "020-architecture/" + FileName;

    // The name the document had before a module of the loops was called a module. It is still read, and so is its
    // column.
    public const string OldFileName = "095-LoopModules.md";
    private const string OldColumn = "Loop module";

    // The document of a migration: under its name, else under the old one; null when it has neither.
    public static string? FileIn(string architecture)
        => new[] { FileName, OldFileName }.Select(name => Path.Combine(architecture, name)).FirstOrDefault(File.Exists);

    private const string KindsNotSaid = "The ledger does not say which uses only name an address: each counts as a use of code.";

    // A use that only names the other unit's address. A unit whose inventory did not say has none.
    public static bool AddressOnly(LedgerUnit unit, string used) => unit.Addresses?.Contains(used, StringComparer.Ordinal) == true;

    // Every use of a unit of one module by a unit of another, among the units in scope.
    public static IReadOnlyList<ModuleEdge> Edges(IReadOnlyList<LedgerUnit> units, Func<string, string?> moduleOf)
    {
        var inScope = units.Where(unit => unit.Out is null).Select(unit => unit.Id).ToHashSet(StringComparer.Ordinal);
        var edges = new List<ModuleEdge>();
        foreach (var unit in units.Where(unit => unit.Out is null).OrderBy(unit => unit.Id, StringComparer.Ordinal))
        {
            if (moduleOf(unit.Id) is not { } from)
            {
                continue;
            }

            foreach (var used in unit.Uses.Where(inScope.Contains).Order(StringComparer.Ordinal))
            {
                if (moduleOf(used) is { } to && to != from)
                {
                    edges.Add(new ModuleEdge(from, to, AddressOnly(unit, used), unit.Id, used));
                }
            }
        }

        return edges;
    }

    // A line per module or namespace (`noun`): those whose code it uses, and those it only names addresses of.
    public static IReadOnlyList<string> UsesLines(IReadOnlyList<string> names, IReadOnlyList<ModuleEdge> edges, bool kindsSaid, string noun = "module")
    {
        var lines = names.Select(name =>
        {
            var code = edges.Where(edge => edge.From == name && !edge.AddressOnly).Select(edge => edge.To).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToList();
            var addresses = edges.Where(edge => edge.From == name && edge.AddressOnly).Select(edge => edge.To).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToList();
            return $"{name} uses {(code.Count > 0 ? string.Join(", ", code) : $"no other {noun}")}" + (addresses.Count > 0 ? $"; names addresses of {string.Join(", ", addresses)}" : string.Empty);
        }).ToList();
        if (!kindsSaid && edges.Count > 0)
        {
            lines.Add(KindsNotSaid);
        }

        return lines;
    }

    // The document's two tables, found by their columns, and what is wrong with them.
    public static (IReadOnlyList<Module> Modules, IReadOnlyList<SharedRow> Shared, IReadOnlyList<string> Findings) Read(string path, IReadOnlyList<LedgerUnit> units)
    {
        var findings = new List<string>();
        void Finding(string what) => findings.Add($"{Path.GetFileName(path)}: {what}");
        var tables = MarkdownFile.Tables(File.ReadAllText(path)).Where(table => table.Count > 0).ToList();
        var byId = units.ToDictionary(unit => unit.Id, StringComparer.Ordinal);
        var namespaces = units.Select(unit => unit.Parent).ToHashSet(StringComparer.Ordinal);
        var modules = new List<Module>();
        var takenBy = new Dictionary<string, string>(StringComparer.Ordinal);
        if (tables.FirstOrDefault(table => (table[0].ContainsKey("Module") || table[0].ContainsKey(OldColumn)) && table[0].ContainsKey("Takes")) is not { } loopTable)
        {
            Finding("it holds no table with the columns Module and Takes.");
            return ([], [], findings);
        }

        foreach (var row in loopTable)
        {
            var name = Cell(row, row.ContainsKey("Module") ? "Module" : OldColumn);
            if (name.Length == 0)
            {
                Finding("a row names no module.");
                continue;
            }

            if (modules.Exists(module => module.Name == name))
            {
                Finding($"the module {name} has two rows.");
                continue;
            }

            var takes = new List<string>();
            foreach (var taken in Cell(row, "Takes").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(entry => entry.Trim('`')))
            {
                if (!byId.ContainsKey(taken) && !namespaces.Contains(taken))
                {
                    Finding($"the module {name} takes '{taken}', which is no namespace and no unit of the ledger.");
                }
                else if (takenBy.TryGetValue(taken, out var other))
                {
                    Finding($"'{taken}' is taken by {other} and by {name}.");
                }
                else if (byId.TryGetValue(taken, out var single) && takenBy.GetValueOrDefault(single.Parent) == name)
                {
                    Finding($"the module {name} takes '{taken}' beside its own namespace {single.Parent}: it says nothing, or it was meant for another row.");
                }
                else
                {
                    takenBy[taken] = name;
                    takes.Add(taken);
                }
            }

            // A unit that is named before its namespace in the same row says nothing either.
            foreach (var unit in takes.Where(taken => byId.TryGetValue(taken, out var single) && takes.Contains(single.Parent, StringComparer.Ordinal) && takes.IndexOf(taken) < takes.IndexOf(single.Parent)))
            {
                Finding($"the module {name} takes '{unit}' beside its own namespace {byId[unit].Parent}: it says nothing, or it was meant for another row.");
            }

            if (takes.Count == 0 && Cell(row, "Takes").Length == 0)
            {
                Finding($"the module {name} takes nothing.");
            }

            var later = new List<string>();
            foreach (var unit in Cell(row, "Proven later").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(entry => entry.Trim('`')).Where(entry => entry is not ("—" or "-")))
            {
                if (byId.ContainsKey(unit))
                {
                    later.Add(unit);
                }
                else
                {
                    Finding($"the module {name} names '{unit}' under 'Proven later', which is no unit of the ledger.");
                }
            }

            modules.Add(new Module(name, takes) { ProvenLater = later, Area = Cell(row, "Area") is { Length: > 0 } area and not ("—" or "-") ? area : null });
        }

        // An area is named for every module or for none: a module's capabilities are in one area.
        if (modules.Exists(module => module.Area is not null))
        {
            foreach (var module in modules.Where(module => module.Area is null))
            {
                Finding($"the module {module.Name} names no area: once one module has an area, each has one.");
            }
        }

        return (modules, ReadShared(tables, byId, modules, Finding), findings);
    }

    private static List<SharedRow> ReadShared(List<IReadOnlyList<IReadOnlyDictionary<string, string>>> tables, Dictionary<string, LedgerUnit> byId, List<Module> modules, Action<string> Finding)
    {
        var shared = new List<SharedRow>();
        foreach (var row in tables.FirstOrDefault(table => table[0].ContainsKey("Shared unit") && table[0].ContainsKey("Goes with")) ?? [])
        {
            var unit = Cell(row, "Shared unit");
            if (!byId.TryGetValue(unit, out var known))
            {
                Finding($"'{unit}' is no unit of the ledger.");
                continue;
            }

            if (known.Out is not null)
            {
                Finding($"the shared unit {unit} is out of scope by {known.Out}.");
                continue;
            }

            if (shared.Exists(other => other.Unit == unit))
            {
                Finding($"the shared unit {unit} has two rows.");
                continue;
            }

            var goesWith = Cell(row, "Goes with") is { Length: > 0 } named and not ("—" or "-") ? named : null;
            if (goesWith is not null && !modules.Exists(module => module.Name == goesWith))
            {
                Finding($"the shared unit {unit} goes with '{goesWith}', which is no module.");
                goesWith = null;
            }

            shared.Add(new SharedRow(unit, goesWith, row.GetValueOrDefault("Contract", string.Empty).Trim()));
        }

        return shared;
    }

    // Puts every unit in scope in its place. A unit the document's shared table names is shared. A unit of a
    // capability goes with the capability's module, whatever its namespace. A unit, or its namespace, that a module
    // takes is that module's. Of the others: what the units of one loop
    // module alone reach, through uses of code, goes with it; what two reach is shared; what none reaches is apart.
    // Without capabilities it gives what it gave before there were any.
    public static ModuleMap Map(IReadOnlyList<LedgerUnit> units, IReadOnlyList<Module>? modules = null, IReadOnlyList<SharedRow>? shared = null, IReadOnlyList<Capability>? capabilities = null)
    {
        var inScope = units.Where(unit => unit.Out is null).ToDictionary(unit => unit.Id, StringComparer.Ordinal);
        var fromDocument = modules is not null;
        modules ??= [.. units.Select(unit => unit.Parent).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).Select(name => new Module(name, [name]))];
        var declared = (shared ?? []).ToDictionary(row => row.Unit, StringComparer.Ordinal);
        var takenBy = modules.SelectMany(module => module.Takes.Select(taken => (taken, module.Name)))
            .GroupBy(pair => pair.taken, StringComparer.Ordinal).ToDictionary(group => group.Key, group => group.First().Name, StringComparer.Ordinal);
        var own = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var unit in inScope.Values.Where(unit => !declared.ContainsKey(unit.Id)))
        {
            if (takenBy.TryGetValue(unit.Id, out var module) || takenBy.TryGetValue(unit.Parent, out module))
            {
                own[unit.Id] = module;
            }
        }

        // A capability is in one module, and its units go with it: the capability says how the work is cut, and the
        // namespace does not.
        var capabilityOf = new Dictionary<string, string>(StringComparer.Ordinal);
        var capabilityModule = new Dictionary<string, string>(StringComparer.Ordinal);
        var moved = new List<string>();
        foreach (var capability in capabilities ?? [])
        {
            var module = Capabilities.ModuleOf(capability, modules, inScope);
            if (module is not null)
            {
                capabilityModule[capability.Id] = module;
            }

            foreach (var unit in capability.Units.Where(unit => inScope.ContainsKey(unit) && !declared.ContainsKey(unit)))
            {
                if (capabilityOf.TryAdd(unit, capability.Id) && module is not null && own.GetValueOrDefault(unit) != module)
                {
                    if (own.TryGetValue(unit, out var taker))
                    {
                        moved.Add($"{unit} is of {capability.Id}, which is in {module}: it goes with {module}, and not with {taker}.");
                    }

                    own[unit] = module;
                }
            }
        }

        var reach = modules.ToDictionary(module => module.Name, module => Reach([.. own.Where(pair => pair.Value == module.Name).Select(pair => pair.Key)], inScope), StringComparer.Ordinal);
        List<string> ReachedBy(string unit) => [.. reach.Where(pair => pair.Value.Contains(unit)).Select(pair => pair.Key).Order(StringComparer.Ordinal)];
        var sharedUnits = declared.Values.Where(row => inScope.ContainsKey(row.Unit)).Select(row => new SharedUnit(row.Unit, ReachedBy(row.Unit), row.GoesWith, Declared: true, row.Contract)).ToList();
        var apart = new List<string>();
        foreach (var unit in inScope.Keys.Where(id => !own.ContainsKey(id) && !declared.ContainsKey(id)).Order(StringComparer.Ordinal).ToList())
        {
            var reachedBy = ReachedBy(unit);
            if (reachedBy.Count == 1)
            {
                own[unit] = reachedBy[0];
            }
            else if (reachedBy.Count == 0)
            {
                apart.Add(unit);
            }
            else
            {
                sharedUnits.Add(new SharedUnit(unit, reachedBy, null, Declared: false));
            }
        }

        // A unit that a module takes and that the shared table names is shared: a hook in one module's file
        // that runs for all. It is said, and it is no finding.
        var notes = declared.Values.Where(row => inScope.ContainsKey(row.Unit)).OrderBy(row => row.Unit, StringComparer.Ordinal)
            .Select(row => (Row: row, Taker: takenBy.GetValueOrDefault(row.Unit) ?? takenBy.GetValueOrDefault(inScope[row.Unit].Parent)))
            .Where(pair => pair.Taker is not null)
            .Select(pair => $"{pair.Row.Unit} is taken by {pair.Taker} and is in the shared table: the shared row wins, and it goes with {pair.Row.GoesWith ?? "no module"}.");
        return new ModuleMap(fromDocument, [.. modules.Select(module => module.Name)], own, [.. sharedUnits.OrderBy(unit => unit.Unit, StringComparer.Ordinal)], apart,
            Edges(units, id => own.GetValueOrDefault(id)), units.Any(unit => unit.Addresses is not null))
        {
            Notes = [.. notes, .. moved.Order(StringComparer.Ordinal)],
            Capability = capabilityOf,
            CapabilityModule = capabilityModule,
            Areas = modules.Where(module => module.Area is not null).ToDictionary(module => module.Name, module => module.Area!, StringComparer.Ordinal),
            ProvenLater = modules.Where(module => module.ProvenLater.Count > 0).ToDictionary(module => module.Name, module => module.ProvenLater, StringComparer.Ordinal),
        };
    }

    // What is wrong with the document once every unit has its place: a shared unit is built with the first loop
    // module that needs it, and one that two modules reach is under a contract, or says why not.
    public static IReadOnlyList<string> MapFindings(ModuleMap map)
    {
        var findings = new List<string>();
        foreach (var shared in map.Shared.Where(shared => shared.Declared))
        {
            if (shared.GoesWith is { } goesWith && map.First(shared) is { } first && map.Names.ToList().IndexOf(goesWith) > map.Names.ToList().IndexOf(first))
            {
                findings.Add($"{FileName}: the shared unit {shared.Unit} goes with {goesWith}, and {first} reaches it first: a shared unit is built with the first module that needs it.");
            }

            if (shared.ReachedBy.Count > 1 && shared.Contract.Length == 0)
            {
                findings.Add($"{FileName}: the shared unit {shared.Unit} is reached by {string.Join(", ", shared.ReachedBy)} and names no contract: the column 'Contract' holds ids of contracts of the target state, or `none:` and why.");
            }
        }

        return findings;
    }

    // The ids of the contracts a shared unit's row names; empty for `none: why` and for an empty cell.
    public static IReadOnlyList<string> ContractsOf(SharedUnit shared)
        => shared.Contract.StartsWith("none", StringComparison.OrdinalIgnoreCase) ? [] : [.. shared.Contract.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(id => id.Trim('`'))];

    public static bool BuiltAndProven(ModuleMap map, string module, IReadOnlyList<LedgerUnit> units, ModuleContext? context = null)
        => Verdict(map, module, units, context).Holds;

    // A module is Built and Proven when it has units, and every unit that goes with it and every shared unit
    // its units reach has both ticks, wherever that shared unit goes. One way out: a unit its row names as proven
    // later needs only Built here, when it is Built, its `Proven by` names a unit of a later module and a
    // decision that stands names it; the later module then needs it Proven. A shared unit without a row holds the
    // first module that reaches it, and so does a contract fixed with the module that names nothing a check
    // can find yet.
    public static ModuleVerdict Verdict(ModuleMap map, string module, IReadOnlyList<LedgerUnit> units, ModuleContext? context = null)
    {
        context ??= ModuleContext.None;
        var byId = units.ToDictionary(unit => unit.Id, StringComparer.Ordinal);
        var names = map.Names.ToList();
        var why = new List<string>();
        var own = map.UnitsOf(module);
        if (own.Count == 0)
        {
            why.Add("it has no units");
        }

        foreach (var shared in map.Shared.Where(shared => !shared.Declared && map.First(shared) == module))
        {
            why.Add($"`{shared.Unit}` is shared and has no row");
        }

        // The units of this module that are proven with a later one, by that module. A unit that is Proven needs no
        // way out any more, and its name says nothing.
        var later = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var unit in map.ProvenLater.GetValueOrDefault(module, []).Where(unit => byId.TryGetValue(unit, out var named) && !named.Has(Tick.Proven)))
        {
            var (with, reason) = LaterWith(map, module, unit, byId, context);
            if (with is null)
            {
                why.Add($"`{unit}` is named under 'Proven later', and {reason}");
            }
            else
            {
                later[unit] = with;
            }
        }

        bool Lacks(string unit) => !byId[unit].Has(Tick.Built) || (!byId[unit].Has(Tick.Proven) && !later.ContainsKey(unit));
        if (own.Where(Lacks).ToList() is { Count: > 0 } lacking)
        {
            why.Add(string.Create(CultureInfo.InvariantCulture, $"{Count(lacking.Count, "unit")} that {(lacking.Count == 1 ? "goes" : "go")} with it {(lacking.Count == 1 ? "lacks" : "lack")} Built or Proven"));
        }

        var reached = map.Shared.Where(shared => shared.ReachedBy.Contains(module, StringComparer.Ordinal) && shared.GoesWith != module).Select(shared => shared.Unit).Where(Lacks).ToList();
        if (reached.Count > 0)
        {
            why.Add(string.Create(CultureInfo.InvariantCulture, $"{Count(reached.Count, "shared unit")} it reaches {(reached.Count == 1 ? "lacks" : "lack")} Built or Proven: {string.Join(", ", reached)}"));
        }

        // What an earlier module left to be proven here.
        foreach (var earlier in names.Take(Math.Max(0, names.IndexOf(module))))
        {
            foreach (var unit in map.ProvenLater.GetValueOrDefault(earlier, []).Where(unit => LaterWith(map, earlier, unit, byId, context).With == module && !byId[unit].Has(Tick.Proven)))
            {
                why.Add($"`{unit}` of {earlier} is proven with this module, and is not Proven");
            }
        }

        why.AddRange(context.Unheld.GetValueOrDefault(module, []));
        return new ModuleVerdict(why.Count == 0, why, [.. later.GroupBy(pair => pair.Value, pair => pair.Key, StringComparer.Ordinal).OrderBy(group => names.IndexOf(group.Key))
            .Select(group => string.Create(CultureInfo.InvariantCulture, $"{Count(group.Count(), "unit")} {(group.Count() == 1 ? "is" : "are")} proven with `{group.Key}`"))]);
    }

    // The later module a unit is proven with, or why its row's word is not taken.
    private static (string? With, string Reason) LaterWith(ModuleMap map, string module, string unit, Dictionary<string, LedgerUnit> byId, ModuleContext context)
    {
        var names = map.Names.ToList();
        if (map.GoesWith(unit) != module)
        {
            return (null, "it does not go with this module");
        }

        if (!byId[unit].Has(Tick.Built))
        {
            return (null, "it is not Built");
        }

        var with = (context.Rows.GetValueOrDefault(unit)?.ProvenBy ?? []).Select(map.GoesWith).FirstOrDefault(other => other is not null && names.IndexOf(other) > names.IndexOf(module));
        if (with is null)
        {
            return (null, "its 'Proven by' in the units table names no unit that goes with a later module");
        }

        return context.Decisions.Any(decision => decision.Status == DecisionFiles.Decided && decision.Touches.Contains(unit, StringComparer.Ordinal))
            ? (with, string.Empty)
            : (null, "no decision that stands names it in 'Touches'");
    }

    // For `bruinet migrate status`: a line per module, what each uses, and the units that are shared or apart.
    public static IReadOnlyList<string> Lines(ModuleMap map, IReadOnlyList<LedgerUnit> units, ModuleContext? context = null)
    {
        var lines = new List<string> { $"Modules, from 020-architecture/{map.Document}:" };
        lines.AddRange(map.Names.Select(name =>
        {
            var needs = Of([.. map.Needs(name).Select(unit => unit.Unit)], units);
            var verdict = Verdict(map, name, units, context);
            return string.Create(CultureInfo.InvariantCulture, $"{Head(map, name, units, context)}; needs {Count(needs.Count, "shared unit")}, {needs.Count(unit => unit.Has(Tick.Built))} built{string.Concat(verdict.Later.Select(line => "; " + line))}");
        }));
        lines.AddRange(UsesLines(map.Names, map.Edges, map.KindsSaid));
        if (map.Shared.Count > 0)
        {
            var groups = map.Names.Select(name => (Name: name, Count: map.Shared.Count(unit => unit.GoesWith == name))).Where(group => group.Count > 0)
                .Append((Name: "no module", Count: map.Shared.Count(unit => unit.GoesWith is null))).Where(group => group.Count > 0).ToList();
            lines.Add(string.Create(CultureInfo.InvariantCulture, $"{Count(map.Shared.Count, "shared unit")}: {string.Join(", ", groups.Select((group, index) => $"{group.Count} {(index > 0 ? string.Empty : group.Count == 1 ? "goes " : "go ")}with {group.Name}"))}"));
        }

        lines.AddRange(map.Notes);
        if (map.Apart.Count > 0)
        {
            lines.Add($"{Count(map.Apart.Count, "unit")} in scope {(map.Apart.Count == 1 ? "is" : "are")} in no module: {string.Join(", ", map.Apart)}");
        }

        return lines;
    }

    // For `bruinet migrate status --module`: one module, its units and the shared units it needs, and whether
    // it is Built and Proven.
    public static (IReadOnlyList<string> Lines, bool BuiltAndProven) Status(ModuleMap map, string module, IReadOnlyList<LedgerUnit> units, bool why, ModuleContext? context = null)
    {
        Known(map, module);
        var own = Of(map.UnitsOf(module), units);
        var verdict = Verdict(map, module, units, context);
        var lines = new List<string> { Head(map, module, units, context) };
        lines.AddRange(verdict.Later);
        lines.AddRange(verdict.Why.Select(reason => "not Built and Proven: " + reason));
        lines.AddRange(UsesLines([module], map.Edges, map.KindsSaid));
        lines.AddRange(StatusReport.UnitLines(own));
        var byId = units.ToDictionary(unit => unit.Id, StringComparer.Ordinal);
        if (map.Needs(module) is { Count: > 0 } needs)
        {
            lines.Add("Shared units it needs:");
            lines.AddRange(needs.Select(shared =>
                $"{shared.Unit}: {(byId[shared.Unit].Has(Tick.Built) ? "built" : "not built")}, {(byId[shared.Unit].Has(Tick.Proven) ? "proven" : "not proven")}; reached by {(shared.ReachedBy.Count > 0 ? string.Join(", ", shared.ReachedBy) : "no module")}; {GoesWith(shared)}"));
        }

        if (why)
        {
            lines.AddRange(own.Where(StatusReport.NotDone).OrderBy(unit => unit.Id, StringComparer.Ordinal).Select(StatusReport.Why));
        }

        return (lines, verdict.Holds);
    }

    // For `bruinet migrate next --module`: what is left for one module, the shared units it needs first.
    public static IReadOnlyList<string> Next(ModuleMap map, string module, IReadOnlyList<LoopWork> work, string? loop, string? outOfScope = null)
    {
        Known(map, module);
        var needs = map.Needs(module).ToDictionary(unit => unit.Unit, StringComparer.Ordinal);
        var own = map.UnitsOf(module).Where(unit => !needs.ContainsKey(unit)).ToHashSet(StringComparer.Ordinal);
        var shown = LoopQueue.Ordered(work, loop).Where(item => needs.ContainsKey(item.Unit) || own.Contains(item.Unit)).ToList();
        var apart = outOfScope is null ? string.Empty : $"; {outOfScope}";
        var unplaced = map.Shared.Where(shared => !shared.Declared && map.First(shared) == module).Select(shared => $"`{shared.Unit}` is shared and has no row").ToList();
        if (shown.Count == 0)
        {
            return [.. unplaced, (loop is null ? $"Nothing is left for the module {module}, and nothing is open" : $"Nothing is left for the {loop} loop in the module {module}") + apart + "."];
        }

        var width = Math.Max(4, shown.Max(item => item.Unit.Length));
        var lines = new List<string>(unplaced);
        if (shown.Exists(item => needs.ContainsKey(item.Unit)))
        {
            lines.Add($"Shared units {module} needs first:");
            lines.AddRange(shown.Where(item => needs.ContainsKey(item.Unit)).Select(item => $"{LoopQueue.Line(item, width)}; {GoesWith(needs[item.Unit])}"));
        }

        if (shown.Exists(item => own.Contains(item.Unit)))
        {
            lines.Add($"The units of {module}:");
            lines.AddRange(shown.Where(item => own.Contains(item.Unit)).Select(item => LoopQueue.Line(item, width)));
        }

        lines.Add(LoopQueue.Summary(shown) + apart);
        return lines;
    }

    private static void Known(ModuleMap map, string module)
    {
        if (!map.Names.Contains(module, StringComparer.Ordinal))
        {
            throw new ArgumentException($"'{module}' is no module of this migration. Modules: {string.Join(", ", map.Names)}{(map.FromDocument ? $" ({Place})" : $" (the namespaces: there is no {Place})")}.");
        }
    }

    private static string Head(ModuleMap map, string module, IReadOnlyList<LedgerUnit> units, ModuleContext? context = null)
    {
        var own = Of(map.UnitsOf(module), units);
        return string.Create(CultureInfo.InvariantCulture, $"{module}: {Count(own.Count, "unit")}, {own.Count(unit => unit.Has(Tick.Built))} built, {own.Count(unit => unit.Has(Tick.Proven))} proven; {(BuiltAndProven(map, module, units, context) ? "Built and Proven" : "not Built and Proven")}");
    }

    // For the index of the modules' status: a table of the modules, and under it why one is not Built and
    // Proven and which units are proven with a later one.
    public static string Table(ModuleMap map, IReadOnlyList<LedgerUnit> units, ModuleContext? context = null)
    {
        var text = new System.Text.StringBuilder().Append(CultureInfo.InvariantCulture, $"\n## The modules\n\nFrom [{map.Document}](../020-architecture/{map.Document}).\n\n| Module | Units | Built | Proven | Built and Proven |\n|---|---|---|---|---|\n");
        var under = new List<string>();
        foreach (var name in map.Names)
        {
            var own = Of(map.UnitsOf(name), units);
            var verdict = Verdict(map, name, units, context);
            text.Append(CultureInfo.InvariantCulture, $"| {name} | {own.Count} | {own.Count(unit => unit.Has(Tick.Built))} | {own.Count(unit => unit.Has(Tick.Proven))} | {(verdict.Holds ? "yes" : "no")} |\n");
            under.AddRange(verdict.Later.Select(line => $"- {name}: {line}."));
            under.AddRange(verdict.Why.Select(reason => $"- {name} is not Built and Proven: {reason}."));
        }

        return text.Append(under.Count > 0 ? "\n" + string.Join('\n', under) + "\n" : string.Empty).ToString();
    }

    private static string GoesWith(SharedUnit unit) => $"goes with {unit.GoesWith ?? "no module"}";

    private static string Count(int count, string what) => string.Create(CultureInfo.InvariantCulture, $"{count} {what}{(count == 1 ? string.Empty : "s")}");

    private static List<LedgerUnit> Of(IReadOnlyList<string> ids, IReadOnlyList<LedgerUnit> units)
    {
        var wanted = ids.ToHashSet(StringComparer.Ordinal);
        return [.. units.Where(unit => wanted.Contains(unit.Id)).OrderBy(unit => unit.Id, StringComparer.Ordinal)];
    }

    // Everything the units reach through uses of code, themselves left out.
    internal static HashSet<string> Reach(IReadOnlyList<string> from, Dictionary<string, LedgerUnit> inScope)
    {
        var reached = new HashSet<string>(StringComparer.Ordinal);
        var queue = new Queue<string>(from);
        while (queue.TryDequeue(out var id))
        {
            foreach (var used in inScope[id].Uses.Where(used => inScope.ContainsKey(used) && !AddressOnly(inScope[id], used)))
            {
                if (reached.Add(used))
                {
                    queue.Enqueue(used);
                }
            }
        }

        return reached;
    }

    private static string Cell(IReadOnlyDictionary<string, string> row, string column) => row.GetValueOrDefault(column, string.Empty).Trim().Trim('`');
}
