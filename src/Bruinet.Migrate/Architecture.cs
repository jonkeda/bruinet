using System.Text.RegularExpressions;

namespace Bruinet.Migrate;

// An architecture state (*.arch.md): the parts, where each is in the code, what may use what, and rules with ids.
// The current state is observed from the code, a target state is decided. Both have one form, so they can be laid
// side by side. The format's reader and form check; CodeCheck holds a decided state to the code.

// WhereCell is the Where cell as written: its backticked paths outside parentheses are what the code check reads.
internal sealed record ArchitecturePart(string Id, string Kind, string Holds, string Where)
{
    public string WhereCell { get; init; } = string.Empty;
}

internal sealed record ArchitectureRule(string Id, string Text, string CheckedBy);

internal sealed record ArchitectureState(
    string File,
    string Name,
    bool Observed,
    IReadOnlyList<ArchitecturePart> Parts,
    IReadOnlyDictionary<string, IReadOnlyList<string>> MayUse,
    IReadOnlyList<ArchitectureRule> Rules,
    IReadOnlyList<ArchitectureContract>? Contracts = null,
    IReadOnlyList<TableOwner>? TableOwners = null);

// A contract between parts or modules: who offers it, whom it is for, and the checks that hold it.
internal sealed record ArchitectureContract(string Id, string Offers, IReadOnlyList<string> For, string HeldBy)
{
    // The names between marks in "Held by": what a check can look for.
    public IReadOnlyList<string> HeldNames { get; init; } = [];

    // The module the contract is fixed with (the column "Fixed with"); empty when it does not say.
    public string FixedWith { get; init; } = string.Empty;
}

// The one owner of a table.
internal sealed record TableOwner(string Table, string Owner);

// A transform rule (T-nnn): how a thing of the source becomes a thing of the target, with a real example of each.
internal sealed record TransformRule(string File, string Id, string FromPart, string ToPart, string DoneBy, IReadOnlyList<string> CheckedBy);

internal static partial class ArchitectureFiles
{
    public const string StateSuffix = ".arch.md";

    private static readonly string[] StateSections = ["Intent", "Parts", "Depends on", "Rules", "Aspects", "Choices", "Open questions"];
    // Contracts and Table owners may be left out; where they are, they have their place.
    private static readonly string[] OptionalSections = ["Contracts", "Table owners"];
    private static readonly string[] SectionOrder = ["Intent", "Parts", "Depends on", "Contracts", "Table owners", "Rules", "Aspects", "Choices", "Open questions"];
    // The known differences of a migration may be a section of its target state, after the others (KnownDifferences).
    private static readonly string[] KnownSections = [.. SectionOrder, KnownDifferences.Section];
    private static readonly string[] RuleFields = ["Id", "From part", "To part", "From", "To", "How", "Done by", "Unless", "Checked by"];
    private static readonly string[] StepColumns = ["Id", "Moves", "By", "Leaves", "Done when", "Needs"];

    // Reads a state and says what is wrong with its form.
    public static (ArchitectureState State, IReadOnlyList<string> Findings) ReadState(string path)
    {
        var findings = new List<string>();
        var name = System.IO.Path.GetFileName(path);
        var sections = MarkdownFile.Sections(File.ReadAllText(path));
        void Finding(string what) => findings.Add($"{name}: {what}");

        var header = sections.FirstOrDefault(section => section.Level == 1)?.Fields() ?? new Dictionary<string, string>();
        foreach (var field in new[] { "Product", "State", "Kind", "Status" }.Where(field => !header.ContainsKey(field)))
        {
            Finding($"the header table has no '{field}'.");
        }

        var kind = header.GetValueOrDefault("Kind", string.Empty).Trim().ToLowerInvariant();
        if (kind is not ("observed" or "decided" or ""))
        {
            Finding($"Kind is '{kind}'; it is 'observed' (read from the code) or 'decided'.");
        }

        if (kind == "observed" && string.IsNullOrWhiteSpace(header.GetValueOrDefault("Commit")))
        {
            Finding("an observed state names the commit it was read from.");
        }

        var titled = sections.Where(section => section.Level == 2).ToList();
        var order = titled.Select(section => section.Title).Where(title => SectionOrder.Contains(title, StringComparer.OrdinalIgnoreCase)).ToList();
        foreach (var missing in StateSections.Where(title => !order.Contains(title, StringComparer.OrdinalIgnoreCase)))
        {
            Finding($"it has no section '{missing}'.");
        }

        // A heading that is almost one of the form's (`Contract`) would be skipped in silence, and its rows with it.
        foreach (var unknown in titled.Select(section => section.Title).Where(title => !KnownSections.Contains(title, StringComparer.OrdinalIgnoreCase)))
        {
            Finding($"it has a section '{unknown}', which the form of a state does not know; the form has {string.Join(", ", KnownSections)}.");
        }

        if (!order.SequenceEqual(SectionOrder.Where(title => order.Contains(title, StringComparer.OrdinalIgnoreCase)), StringComparer.OrdinalIgnoreCase))
        {
            Finding($"its sections are out of order; the order is {string.Join(", ", order.Exists(title => OptionalSections.Contains(title, StringComparer.OrdinalIgnoreCase)) ? SectionOrder : StateSections)}.");
        }

        MarkdownSection? Section(string title) => titled.FirstOrDefault(section => section.Title.Equals(title, StringComparison.OrdinalIgnoreCase));

        if (Section("Intent") is { } intent && intent.Text.Length == 0)
        {
            Finding("Intent is empty: two or three sentences on what this architecture is for.");
        }

        var parts = ReadParts(Section("Parts"), Finding);
        var mayUse = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
        foreach (var row in Section("Depends on")?.Table() ?? [])
        {
            var part = Cell(row, "Part");
            var uses = Cell(row, "May use").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Where(used => used is not ("nothing" or "—" or "-")).ToList();
            mayUse[part] = uses;
            foreach (var unknown in uses.Append(part).Where(id => parts.All(known => known.Id != id)).Distinct(StringComparer.Ordinal))
            {
                Finding($"Depends on names '{unknown}', which is no part.");
            }
        }

        var contracts = Section("Contracts") is { } contractSection ? ReadContracts(contractSection, Finding) : null;
        var owners = Section("Table owners") is { } ownerSection ? ReadOwners(ownerSection, Finding) : null;
        var rules = ReadRules(Section("Rules"), Finding);
        return (new ArchitectureState(path, header.GetValueOrDefault("State", name), kind == "observed", parts, mayUse, rules, contracts, owners), findings);
    }

    private static List<ArchitectureContract> ReadContracts(MarkdownSection section, Action<string> Finding)
    {
        var contracts = new List<ArchitectureContract>();
        foreach (var row in section.Table())
        {
            var contract = new ArchitectureContract(Cell(row, "Id"), Cell(row, "Offers"), Names(Cell(row, "For")), Cell(row, "Held by"))
            {
                HeldNames = [.. Marked().Matches(row.GetValueOrDefault("Held by", string.Empty)).Select(match => match.Groups["name"].Value.Trim()).Where(found => found.Length > 0)],
                FixedWith = Cell(row, "Fixed with") is "—" or "-" ? string.Empty : Cell(row, "Fixed with"),
            };
            if (!ContractId().IsMatch(contract.Id))
            {
                Finding($"the contract id '{contract.Id}' is not of the form C-1.");
            }
            else if (contracts.Any(other => other.Id == contract.Id))
            {
                Finding($"the contract id {contract.Id} is used twice.");
            }

            if (contract.Offers.Length == 0)
            {
                Finding($"{contract.Id} does not say who offers it.");
            }

            if (contract.For.Count == 0)
            {
                Finding($"{contract.Id} does not say whom it is for.");
            }

            if (contract.HeldBy.Length == 0)
            {
                Finding($"{contract.Id} does not say what holds it: a contract nothing holds is prose.");
            }
            else if (contract.HeldNames.Count == 0)
            {
                Finding($"{contract.Id}: its 'Held by' has no name between marks (`…`): a rule of the state, a recorded exchange or a test in the results. Text that names nothing a check can find holds nothing.");
            }

            contracts.Add(contract);
        }

        if (contracts.Count == 0)
        {
            Finding("Contracts has no table of Id, Offers, For, Holds and Held by.");
        }

        return contracts;
    }

    // One owner per table; one owner may have many tables.
    private static List<TableOwner> ReadOwners(MarkdownSection section, Action<string> Finding)
    {
        var owners = new List<TableOwner>();
        foreach (var row in section.Table())
        {
            var owner = new TableOwner(Cell(row, "Table"), Cell(row, "Owner"));
            if (owner.Table.Length == 0)
            {
                Finding("a row of Table owners names no table.");
                continue;
            }

            if (owner.Owner.Length == 0)
            {
                Finding($"the table '{owner.Table}' has no owner.");
                continue;
            }

            if (owners.FirstOrDefault(other => other.Table == owner.Table) is { } first)
            {
                Finding(first.Owner == owner.Owner ? $"the table '{owner.Table}' is there twice." : $"the table '{owner.Table}' has two owners: {first.Owner} and {owner.Owner}.");
                continue;
            }

            owners.Add(owner);
        }

        if (owners.Count == 0 && section.Table().Count == 0)
        {
            Finding("Table owners has no table of Table and Owner.");
        }

        return owners;
    }

    private static List<string> Names(string cell)
        => [.. cell.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(name => name.Trim('`')).Where(name => name.Length > 0)];

    private static List<ArchitecturePart> ReadParts(MarkdownSection? section, Action<string> Finding)
    {
        var parts = new List<ArchitecturePart>();
        foreach (var row in section?.Table() ?? [])
        {
            var part = new ArchitecturePart(Cell(row, "Id"), Cell(row, "Kind"), Cell(row, "Holds"), Cell(row, "Where")) { WhereCell = row.GetValueOrDefault("Where", string.Empty).Trim() };
            if (part.Id.Length == 0)
            {
                Finding("a part has no id.");
                continue;
            }

            if (parts.Any(other => other.Id == part.Id))
            {
                Finding($"the part '{part.Id}' is there twice.");
            }

            if (part.Where.Length == 0)
            {
                Finding($"the part '{part.Id}' has no 'Where': the folders, files or crates that are this part make the rest checkable.");
            }

            parts.Add(part);
        }

        if (section is not null && parts.Count == 0)
        {
            Finding("Parts has no table of Id, Kind, Holds and Where.");
        }

        return parts;
    }

    private static List<ArchitectureRule> ReadRules(MarkdownSection? section, Action<string> Finding)
    {
        var rules = new List<ArchitectureRule>();
        foreach (var row in section?.Table() ?? [])
        {
            var rule = new ArchitectureRule(Cell(row, "Id"), Cell(row, "Rule"), Cell(row, "Checked by"));
            if (!RuleId().IsMatch(rule.Id))
            {
                Finding($"the rule id '{rule.Id}' is not of the form ARC.R1.");
            }
            else if (rules.Any(other => other.Id == rule.Id))
            {
                Finding($"the rule id {rule.Id} is used twice.");
            }

            if (rule.Text.Length == 0)
            {
                Finding($"{rule.Id} has no sentence.");
            }

            if (rule.CheckedBy.Length == 0)
            {
                Finding($"{rule.Id} does not say what checks it: a rule nothing checks is prose.");
            }

            rules.Add(rule);
        }

        return rules;
    }

    // Reads a transform rule and says what is wrong with its form. Its two examples are files beside it.
    public static (TransformRule Rule, IReadOnlyList<string> Findings) ReadRule(string path)
    {
        var findings = new List<string>();
        var name = System.IO.Path.GetFileName(path);
        var sections = MarkdownFile.Sections(File.ReadAllText(path));
        var fields = sections.FirstOrDefault(section => section.Level == 1)?.Fields() ?? new Dictionary<string, string>();
        foreach (var field in RuleFields.Where(field => string.IsNullOrWhiteSpace(fields.GetValueOrDefault(field))))
        {
            findings.Add($"{name}: it has no '{field}'.");
        }

        var doneBy = fields.GetValueOrDefault("Done by", string.Empty).Trim().ToLowerInvariant();
        if (doneBy is not ("tool" or "agent" or "person" or ""))
        {
            findings.Add($"{name}: Done by is '{doneBy}'; it is tool, agent or person.");
        }

        foreach (var side in new[] { "From", "To" })
        {
            foreach (Match link in ExampleLink().Matches(fields.GetValueOrDefault(side, string.Empty)))
            {
                var example = System.IO.Path.GetFullPath(System.IO.Path.Combine(System.IO.Path.GetDirectoryName(path)!, link.Groups["path"].Value.Split('#')[0]));
                if (!File.Exists(example))
                {
                    findings.Add($"{name}: its {side} example {link.Groups["path"].Value} is not there.");
                }
            }

            if (fields.ContainsKey(side) && !ExampleLink().IsMatch(fields[side]))
            {
                findings.Add($"{name}: {side} links to no example file: a real example of each side is what makes it an instruction.");
            }
        }

        var id = fields.GetValueOrDefault("Id", string.Empty).Trim();
        if (id.Length > 0 && !name.StartsWith(id, StringComparison.Ordinal))
        {
            findings.Add($"{name}: its Id is {id}; the file is named after its id.");
        }

        return (new TransformRule(path, id, fields.GetValueOrDefault("From part", string.Empty).Trim(), fields.GetValueOrDefault("To part", string.Empty).Trim(), doneBy,
            MarkdownFile.Ids(fields.GetValueOrDefault("Checked by"))), findings);
    }

    // What is wrong with a route: the steps between two states, each one a state that still builds and ships.
    public static IReadOnlyList<string> CheckRoute(string path, IReadOnlyCollection<string> ruleIds, IReadOnlyCollection<string> targetRuleIds)
    {
        var findings = new List<string>();
        var name = System.IO.Path.GetFileName(path);
        var steps = MarkdownFile.Sections(File.ReadAllText(path)).Select(section => section.Table()).FirstOrDefault(table => table.Count > 0 && table[0].ContainsKey("Moves")) ?? [];
        if (steps.Count == 0)
        {
            return [$"{name}: it has no table of steps ({string.Join(", ", StepColumns)})."];
        }

        var ids = steps.Select(step => Cell(step, "Id").Split(' ')[0]).ToList();
        foreach (var step in steps)
        {
            var id = Cell(step, "Id").Split(' ')[0];
            foreach (var column in StepColumns.Where(column => column is not ("Needs" or "By") && Cell(step, column).Length == 0))
            {
                findings.Add($"{name}: step {id} has no '{column}'.");
            }

            foreach (var rule in MarkdownFile.Ids(Cell(step, "By")).Where(rule => rule.StartsWith('T') && !ruleIds.Contains(rule)))
            {
                findings.Add($"{name}: step {id} is done by {rule}, which is no transform rule here.");
            }

            foreach (var needed in MarkdownFile.Ids(Cell(step, "Needs")).Where(needed => !ids.Contains(needed)))
            {
                findings.Add($"{name}: step {id} needs {needed}, which is no step.");
            }

            foreach (var rule in MarkdownFile.Ids(Cell(step, "Leaves")).Where(rule => rule.Contains(".R", StringComparison.Ordinal) && !targetRuleIds.Contains(rule)))
            {
                findings.Add($"{name}: step {id} leaves {rule} holding, which is no rule of the target.");
            }
        }

        foreach (var twice in ids.GroupBy(id => id, StringComparer.Ordinal).Where(group => group.Count() > 1))
        {
            findings.Add($"{name}: the step id {twice.Key} is used twice.");
        }

        return findings;
    }

    // The gap between two states: what goes, what comes, what a transform rule joins, and what no rule reaches yet.
    public static IReadOnlyList<string> Gap(ArchitectureState from, ArchitectureState to, IReadOnlyList<TransformRule> rules)
    {
        var lines = new List<string> { $"From {from.Name} to {to.Name}" };
        var joined = rules.Where(rule => from.Parts.Any(part => part.Id == rule.FromPart) && to.Parts.Any(part => part.Id == rule.ToPart)).ToList();
        lines.AddRange(joined.OrderBy(rule => rule.Id, StringComparer.Ordinal).Select(rule => $"  {rule.FromPart} -> {rule.ToPart}   by {rule.Id} ({rule.DoneBy})"));
        var reachedFrom = joined.Select(rule => rule.FromPart).ToHashSet(StringComparer.Ordinal);
        var reachedTo = joined.Select(rule => rule.ToPart).ToHashSet(StringComparer.Ordinal);
        var stays = from.Parts.Select(part => part.Id).Intersect(to.Parts.Select(part => part.Id), StringComparer.Ordinal).ToHashSet(StringComparer.Ordinal);
        lines.AddRange(stays.Order(StringComparer.Ordinal).Select(id => $"  {id} stays"));
        lines.AddRange(from.Parts.Where(part => !reachedFrom.Contains(part.Id) && !stays.Contains(part.Id)).Select(part => $"  {part.Id} goes, and no transform rule says where to"));
        lines.AddRange(to.Parts.Where(part => !reachedTo.Contains(part.Id) && !stays.Contains(part.Id)).Select(part => $"  {part.Id} comes, and no transform rule builds it"));
        lines.Add($"{joined.Count} transform rules join {reachedFrom.Count} of {from.Parts.Count} source parts to {reachedTo.Count} of {to.Parts.Count} target parts; the target has {to.Rules.Count} rules.");
        return lines;
    }

    // What is wrong at the borders of a state that has contracts or table owners: a name that is no part and no
    // module, a use of one module's code by another that no contract covers, a table of the ledger without an owner.
    // The contracts of a state none of whose names is there: a rule of the state, or what `found` knows (a recorded
    // exchange, a test in the results).
    public static IReadOnlyList<ArchitectureContract> Unheld(ArchitectureState state, Func<string, bool> found)
        => [.. (state.Contracts ?? []).Where(contract => contract.HeldNames.Count > 0 && !contract.HeldNames.Any(named => state.Rules.Any(rule => rule.Id == named) || found(named)))];

    // `found`: whether a name is a recorded exchange or a test in the results; null when there is no migration to ask.
    // `fixable`: the modules a contract may be fixed with.
    public static IReadOnlyList<string> CheckBorders(ArchitectureState state, IReadOnlyCollection<string>? modules, IReadOnlyList<ModuleEdge>? edges, IReadOnlyCollection<string>? tables, Func<string, bool>? found = null, IReadOnlyCollection<string>? fixable = null)
    {
        var findings = new List<string>();
        var name = System.IO.Path.GetFileName(state.File);
        var nothing = modules is null ? "no part of this state" : "no part of this state and no module of the migration";
        bool Known(string named) => state.Parts.Any(part => part.Id == named) || modules?.Contains(named) == true;

        foreach (var contract in state.Contracts ?? [])
        {
            foreach (var named in contract.For.Prepend(contract.Offers).Where(named => named.Length > 0 && !Known(named)).Distinct(StringComparer.Ordinal))
            {
                findings.Add($"{name}: {contract.Id} names '{named}', which is {nothing}.");
            }
        }

        foreach (var contract in state.Contracts ?? [])
        {
            if (contract.FixedWith.Length > 0 && fixable is not null && !fixable.Contains(contract.FixedWith))
            {
                findings.Add($"{name}: {contract.Id} is fixed with '{contract.FixedWith}', which is no module of the migration.");
            }
        }

        // A contract is held by something a check can find. One that is fixed with a module may name what is
        // not there yet: that is a line of that module, which is not Built and Proven until it is there.
        foreach (var contract in found is null ? [] : Unheld(state, found).Where(contract => contract.FixedWith.Length == 0))
        {
            findings.Add($"{name}: {contract.Id} is held by {string.Join(", ", contract.HeldNames.Select(named => $"`{named}`"))}, and none is a rule of this state, a recorded exchange or a test in the results. A contract that is fixed with a module says so in 'Fixed with'.");
        }

        // A unit that only names another module's address runs none of its code: that border is the addresses', and
        // no contract between the two modules is asked for it.
        if (state.Contracts is { } contracts)
        {
            foreach (var edge in (edges ?? []).Where(edge => !edge.AddressOnly).GroupBy(edge => (edge.From, edge.To)).Select(group => group.First())
                .Where(edge => !contracts.Any(contract => contract.Offers == edge.To && contract.For.Contains(edge.From, StringComparer.Ordinal))))
            {
                findings.Add($"{name}: {edge.From} uses {edge.To} ({edge.Unit} uses {edge.Used}) and no contract that {edge.To} offers is for {edge.From}.");
            }
        }

        if (state.TableOwners is { } owners)
        {
            foreach (var owner in owners)
            {
                if (!Known(owner.Owner))
                {
                    findings.Add($"{name}: the owner '{owner.Owner}' of the table '{owner.Table}' is {nothing}.");
                }

                if (tables is not null && !tables.Contains(owner.Table))
                {
                    findings.Add($"{name}: '{owner.Table}' is no table of the ledger: a table is named by its unit's id.");
                }
            }

            findings.AddRange((tables ?? []).Where(table => owners.All(owner => owner.Table != table)).Order(StringComparer.Ordinal).Select(table => $"{name}: the table '{table}' of the ledger has no owner."));
        }

        return findings;
    }

    private static string Cell(IReadOnlyDictionary<string, string> row, string column) => row.GetValueOrDefault(column, string.Empty).Trim().Trim('`');

    [GeneratedRegex(@"^[A-Z][A-Z0-9]*\.R\d+$", RegexOptions.CultureInvariant)]
    private static partial Regex RuleId();

    [GeneratedRegex(@"^C-\d+$", RegexOptions.CultureInvariant)]
    private static partial Regex ContractId();

    [GeneratedRegex("`(?<name>[^`]+)`", RegexOptions.CultureInvariant)]
    private static partial Regex Marked();

    [GeneratedRegex(@"\]\((?<path>[^)\s]+)\)", RegexOptions.CultureInvariant)]
    private static partial Regex ExampleLink();
}
