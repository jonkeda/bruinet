using System.CommandLine;
using System.Diagnostics;
using System.Globalization;
using Bruinet.Migrate;

namespace Bruinet.Cli.Migrate;

/// <summary>What a step of the proof does: a command of bruinet's, the switch's word in the route table, or the suite
/// run through the proxy.</summary>
internal enum ProveKind
{
    Bruinet,
    Switch,
    Suite,
}

/// <summary>
/// One step of the proof and switch of a capability or a unit: its name, the command line it runs (for a reader), what to do when it fails,
/// what it runs, whether the new app must answer while it runs (its address is <c>{app}</c> in the arguments), the head
/// of a suite's run, and the ticks the unit must have after it.
/// </summary>
internal sealed record ProveStep(string Name, string Line, string IfFails, ProveKind Kind, IReadOnlyList<string> Args, bool NewApp = false, string? Head = null, IReadOnlyList<string>? Ticks = null)
{
    // A step after the switch: when it fails, the switch is taken back.
    public bool AfterSwitch { get; init; }

    // The compare: its exit is not its verdict; the report it wrote is read (CompareVerdicts).
    public bool ReadsCompare { get; init; }
}

/// <summary>What a step did: its exit and the line that says it (the command's last line on its error stream).</summary>
internal sealed record StepOutcome(int Exit, string Said);

// bruinet migrate prove: the proof and switch of a capability, or of a unit, as one command (Python2Rust 12.35, 03c 2.1). Its steps are the
// commands that exist, in the order a switch needs them; it stops at the first that fails and names it.
internal static class ProveCommand
{
    public const string AppPlace = "{app}";

    public static Command Build(CliIo io)
    {
        var unit = new Argument<string>("name") { Description = $"What to prove, and with --switch to switch: a capability, by its id in the capabilities table ({Capabilities.Place}), or a unit, by its id in the ledger." };
        var doSwitch = new Option<bool>("--switch") { Description = "After the gate: the rows of the route table of the capability's units, or of the unit, set to `new`, the route table checked, the suite run through the proxy on each head, and the check that sets Switched. A step after the switch that fails takes back the rows this run changed, and no row that was `new` before it." };
        var heads = new Option<string[]>("--head") { Description = "The heads parity and the suite through the proxy run on, in order: http (no browser) and browser (the suite's own default). Default: http, then browser.", AllowMultipleArgumentsPerToken = true };
        var from = new Option<string?>("--from") { Description = "Start at this step, by its name; the steps before it are not run. For a run again after a failure was mended, when what the steps before it proved has not changed: the check still reads every report by its marks, but a parity report carries none." };
        var plan = new Option<bool>("--plan") { Description = "Print the steps, in order, with what each runs, and run nothing." };
        var migration = MigrateCommands.MigrationOption();
        var command = new Command("prove", $"The proof and switch of a capability, or of a unit, as one command. A name is a capability first, where the record has a capabilities table ({Capabilities.Place}), then a unit; what is said of the unit below holds for the capability, by its own ticks, and its switch is of every row of its units. Its steps are the migration's own commands, in this order, each where the settings ({MigrationSettings.Place}) and the record have what it needs: the old app's answers recorded for the rows of the table of requests that have none ('exchanges run --record') and all of them proven again ('exchanges run --prove'); the new app started with its bridge, the decided answers that are due recorded for the unit and every unit that is Built ('exchanges record --decided --unit') and every exchange compared ('exchanges compare'); the known differences ('differences'); parity on each head ('parity'); the ticks ('check --why'), after which the unit must be Built and Proven; and the gate ('gate'). With --switch: the unit's word in the route table, 'routes check', the suite through the proxy on each head, and the check again, after which the unit must be Switched. It stops at the first step that fails, names it and says what to do: that failure is where an agent is called, and the call gets a row in the migration's friction log. A step after the switch that fails takes the switch back: the rows this run changed, and no other. Exit 0 when every step passed, 1 at a failure, 2 when it cannot run.")
        {
            unit, doSwitch, heads, from, plan, migration,
        };
        command.Action(io, async (parsed, cancel) =>
        {
            var folder = MigrateCommands.Find(io, parsed.GetValue(migration));
            var name = parsed.GetValue(unit)!;
            var settings = File.Exists(Path.Combine(folder.Root, MigrationSettings.Place)) ? MigrationSettings.Of(folder) : null;
            var (steps, left) = Plan(folder, settings, name, parsed.GetValue(doSwitch), Heads(parsed.GetValue(heads)));
            foreach (var line in left)
            {
                await io.Out.WriteLineAsync("not run   " + line).ConfigureAwait(false);
            }

            if (parsed.GetValue(plan))
            {
                foreach (var (step, number) in steps.Select((step, index) => (step, index + 1)))
                {
                    await io.Out.WriteLineAsync($"{number,2}. {step.Name,-16} {step.Line}").ConfigureAwait(false);
                }

                return 0;
            }

            using var executor = new ProveExecutor(io, folder, settings, name);
            return await ProveRun.RunAsync(steps, parsed.GetValue(from), executor.RunAsync, executor.UndoSwitch, io.Out, cancel).ConfigureAwait(false);
        });
        return command;
    }

    // The heads, each once, in the order given; http and then the browser by default.
    internal static IReadOnlyList<string> Heads(string[]? given)
    {
        var heads = (given ?? []).SelectMany(head => head.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (heads.FirstOrDefault(head => head is not ("http" or "browser")) is { } other)
        {
            throw new ArgumentException($"--head is '{other}': it is http or browser.");
        }

        return heads.Count > 0 ? heads : ["http", "browser"];
    }

    /// <summary>The steps of a unit's proof, in order, and a line for each step the migration has nothing for.</summary>
    internal static (IReadOnlyList<ProveStep> Steps, IReadOnlyList<string> Left) Plan(MigrationFolder folder, MigrationSettings? settings, string unit, bool doSwitch, IReadOnlyList<string> heads)
    {
        var work = TickCommand.Work(folder);
        var capability = TickCommand.CapabilityOf(work, unit);
        if (capability is null && !work.Scoped.Any(found => found.Id == unit))
        {
            throw new ArgumentException(work.Capabilities is null ? $"There is no unit '{unit}' in the ledger." : $"There is no capability and no unit '{unit}'.");
        }

        TickCommand.RefuseUnitOfCapability(work, unit, "prove");

        var root = Path.GetDirectoryName(folder.Root)!;
        string[] at = ["--migration", root];
        var steps = new List<ProveStep>();
        var left = new List<string>();
        var exchanges = File.Exists(Path.Combine(folder.Root, ExchangeSettings.FileName));
        var oldApp = settings?.Apps.ContainsKey("old") == true;
        var newApp = settings?.Apps.ContainsKey("new") == true;
        // The old app's answers: the rows that have none recorded, then every answer again after another start and in
        // both orders. Recording when nothing is new would write over answers that are only to be proven.
        if (exchanges && oldApp)
        {
            var unrecorded = Unrecorded(folder);
            if (unrecorded.Count > 0)
            {
                steps.Add(new("record", "bruinet migrate exchanges run --record", "The old app's answers to the new rows of the table of requests could not be recorded: read the lines above. A row may be written wrong (its form, its unit, its fields).", ProveKind.Bruinet, ["migrate", "exchanges", "run", "--record", .. at]));
            }
            else
            {
                left.Add("record: every row of the table of requests has its old answer recorded.");
            }

            steps.Add(new("prove-old", "bruinet migrate exchanges run --prove", "An old answer changes on another start or in the other order: a value drawn at random wants a row of Left out, by a pattern or a kind (AD-062); an exchange that leans on the one before it wants the reset mended. The old app is not changed.", ProveKind.Bruinet, ["migrate", "exchanges", "run", "--prove", .. at]));
        }
        else
        {
            left.Add(exchanges ? "record, prove-old: the settings have no old app." : $"record, prove-old: the record has no {ExchangeSettings.FileName}.");
        }

        NewSteps(folder, settings, capability?.Units ?? [unit], work, exchanges, at, steps, left);

        // Parity, one run of the suite on each app per head.
        if (settings?.Suite is not null)
        {
            steps.AddRange(heads.Select(head => new ProveStep($"parity-{head}", $"bruinet migrate parity{(head == "browser" ? string.Empty : $" --head {head}")}", $"A scenario does not do the same on both apps on the {head} head: read the report ({ParityRun.ReportFor(head)}). Mend the new app; a scenario that is wrong is the suite's to mend, with the spec it comes from.", ProveKind.Bruinet, ["migrate", "parity", .. head == "browser" ? Array.Empty<string>() : ["--head", head], .. at])));
        }
        else
        {
            left.Add("parity: the settings name no suite.");
        }

        steps.Add(new("check", "bruinet migrate check --why", $"A tick was taken away, the check has a finding, or {unit} is not Built and Proven: read its 'not' lines. Built waits for the new app's tests stamped for the code as it is (bruinet migrate test-new).", ProveKind.Bruinet, ["migrate", "check", "--why", .. at], Ticks: ["Built", "Proven"]));
        // What proves a capability is worked out; what proves a unit is in its row.
        var asksExchanges = capability is not null ? TickCheck.ProvenBy(capability, work.Evidence) == TickCheck.ExchangesWord
            : work.Rows.FirstOrDefault(row => row.Unit == unit)?.ProvenBy.Contains(TickCheck.ExchangesWord, StringComparer.Ordinal) == true;
        steps.Add(new("gate", $"bruinet migrate gate {unit}", "The gate is shut: read why. Nothing is switched.", ProveKind.Bruinet, ["migrate", "gate", unit, .. asksExchanges && newApp ? new[] { "--app", AppPlace } : [], .. at], NewApp: asksExchanges && newApp));
        if (!doSwitch)
        {
            left.Add("switch: not asked for (--switch).");
            return (steps, left);
        }

        SwitchSteps(folder, settings, unit, heads, at, steps, left);
        return (steps, left);
    }

    // The new app: the decided answers that are due, then every exchange compared, on one start; then the known
    // differences, which ask no app.
    private static void NewSteps(MigrationFolder folder, MigrationSettings? settings, IReadOnlyList<string> named, TickCommand.Worked work, bool exchanges, string[] at, List<ProveStep> steps, List<string> left)
    {
        if (!exchanges)
        {
            return;
        }

        var mail = ExchangeSettings.Read(Path.Combine(folder.Root, ExchangeSettings.FileName), known: false).Settings?.Mail == true;
        var why = settings?.Apps.ContainsKey("new") != true ? "the settings have no new app"
            : mail ? "the exchanges hold mail, and the settings do not say how the new app is given a mail recorder's port: run them with --mail-port"
            : null;
        if (why is not null)
        {
            left.Add($"decided, compare: {why}.");
        }
        else
        {
            var unitOf = ExchangeFacts.UnitOf(folder);
            var built = work.Verdicts.Where(verdict => verdict.Tick == Tick.Built && verdict.Holds).Select(verdict => verdict.Unit).Concat(named);
            var units = built.Where(unitOf.Values.Contains).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToList();
            if (units.Count > 0)
            {
                steps.Add(new("decided", $"bruinet migrate exchanges record --decided --unit {string.Join(' ', units)}", "A decided answer that is due could not be recorded. The new app does not answer the request; or the answer must be decided first (migration-decide) and given a known difference.", ProveKind.Bruinet, ["migrate", "exchanges", "record", "--decided", "--app", AppPlace, "--unit", .. units, .. at], NewApp: true));
            }

            steps.Add(new("compare", "bruinet migrate exchanges compare", "An exchange differs from its decided answer, or from the old app's answer where its unit is proven by its exchanges or no known difference names it. Mend the new app; or, where no decision covers the difference, stop: it is decided first (migration-decide), and only then given a known difference and a decided answer. Never record a decided answer to make a compare pass.", ProveKind.Bruinet, ["migrate", "exchanges", "compare", "--app", AppPlace, .. at], NewApp: true) { ReadsCompare = true });
        }

        steps.Add(new("differences", "bruinet migrate differences", "A known difference is not held, or its row is wrong: give it the test or the decided answer it names, or mend the row.", ProveKind.Bruinet, ["migrate", "differences", .. at]));
    }

    // After the gate: the switch's word, the route table checked, the suite through the proxy, and the check again.
    private static void SwitchSteps(MigrationFolder folder, MigrationSettings? settings, string unit, IReadOnlyList<string> heads, string[] at, List<ProveStep> steps, List<string> left)
    {
        var table = RouteTable(folder, settings) ?? throw new ArgumentException("There is no route table to switch in: neither the settings' proxy.routes nor the units table's 'Routes' names one.");
        steps.Add(new("switch", $"{unit}: `new` in {Path.GetFileName(table)}", "The route table has no row of it, or a row that cannot be read.", ProveKind.Switch, [table, unit]));
        steps.Add(new("routes", "bruinet migrate routes check", "The route table has a finding: the switch is taken back.", ProveKind.Bruinet, ["migrate", "routes", "check", .. settings?.Proxy is null ? new[] { "--routes", table } : [], .. at]) { AfterSwitch = true });
        if (settings?.Suite is { } suite && settings.Proxy is not null)
        {
            steps.AddRange(heads.Select(head => new ProveStep($"proxy-{head}", $"{ParityRun.AppVariable}=proxy{(head == "browser" ? string.Empty : $" BRUINET_HEAD={head}")} dotnet test {suite}", $"The suite fails through the proxy on the {head} head: the switch is taken back. Read the failures; a cookie or a session one app does not read from the other is the usual cause.", ProveKind.Suite, [settings.PathOf(suite)], Head: head) { AfterSwitch = true }));
        }
        else
        {
            left.Add("the suite through the proxy: the settings name no suite and proxy.");
        }

        steps.Add(new("switched", "bruinet migrate check --why", $"{unit} is not Switched, or the check took a tick away: the switch is taken back.", ProveKind.Bruinet, ["migrate", "check", "--why", .. at], Ticks: ["Switched"]) { AfterSwitch = true });
    }

    // The rows of the table of requests with no file, or a file with its request alone.
    internal static IReadOnlyList<string> Unrecorded(MigrationFolder folder)
    {
        var file = Path.Combine(folder.Root, RequestTable.FileName);
        var (settings, _) = ExchangeSettings.Read(Path.Combine(folder.Root, ExchangeSettings.FileName), known: false);
        if (settings is null || !File.Exists(file) || RequestTable.Read(file).Table is not { } table)
        {
            return [];
        }

        return [.. table.Rows.Select(row => row.Name).Where(name => !File.Exists(ExchangeRun.FileOf(settings.Folder, name)) || !ExchangeRun.Load(settings.Folder, name).IsWhole)];
    }

    // The route table: the proxy's of the settings, or the units table's 'Routes'.
    internal static string? RouteTable(MigrationFolder folder, MigrationSettings? settings)
        => settings?.Proxy is { } proxy ? settings.PathOf(proxy.Routes)
            : TickCommand.UnitsFields(folder).TryGetValue("Routes", out var named) && named.Trim('`', ' ') is { Length: > 0 } path ? Path.GetFullPath(path, folder.Root) : null;
}

// The steps run in order: each said before it runs and after, the run stopped at the first that fails, with its name,
// what it said and what to do; at the end a line per step with its exit and its minutes.
internal static class ProveRun
{
    public static async Task<int> RunAsync(IReadOnlyList<ProveStep> steps, string? from, Func<ProveStep, CancellationToken, Task<StepOutcome>> run, Func<CancellationToken, Task<string?>> undoSwitch, TextWriter output, CancellationToken cancel)
    {
        var start = 0;
        if (from is { Length: > 0 })
        {
            start = steps.ToList().FindIndex(step => step.Name == from);
            if (start < 0)
            {
                throw new ArgumentException($"--from is '{from}', and there is no such step: {string.Join(", ", steps.Select(step => step.Name))}.");
            }
        }

        var done = new List<(ProveStep Step, StepOutcome Outcome, TimeSpan Took)>();
        var switched = false;
        foreach (var (step, number) in steps.Select((step, index) => (step, index + 1)).Skip(start))
        {
            await output.WriteLineAsync($"== {number}/{steps.Count} {step.Name}: {step.Line}").ConfigureAwait(false);
            var clock = Stopwatch.StartNew();
            var outcome = await run(step, cancel).ConfigureAwait(false);
            done.Add((step, outcome, clock.Elapsed));
            switched |= step.Kind == ProveKind.Switch && outcome.Exit == 0;
            await output.WriteLineAsync($"== {step.Name}: {(outcome.Exit == 0 ? "passed" : $"failed (exit {outcome.Exit})")}: {outcome.Said}").ConfigureAwait(false);
            if (outcome.Exit != 0)
            {
                var undone = switched && step.AfterSwitch ? await undoSwitch(cancel).ConfigureAwait(false) : null;
                await Summary(output, done).ConfigureAwait(false);
                await output.WriteLineAsync($"Stopped at step {number}, {step.Name}: {outcome.Said}").ConfigureAwait(false);
                if (undone is not null)
                {
                    await output.WriteLineAsync(undone).ConfigureAwait(false);
                }

                await output.WriteLineAsync($"What to do: {step.IfFails}").ConfigureAwait(false);
                await output.WriteLineAsync($"This failure is where an agent is called: it mends what is the unit's or the data's, writes a row in the migration's friction log, and runs this again (--from {step.Name} when nothing before it changed).").ConfigureAwait(false);
                return outcome.Exit == 2 ? 2 : 1;
            }
        }

        await Summary(output, done).ConfigureAwait(false);
        await output.WriteLineAsync($"Every step passed: {done.Count} of {steps.Count} run{(start > 0 ? $", from {steps[start].Name}" : string.Empty)}.").ConfigureAwait(false);
        return 0;
    }

    private static async Task Summary(TextWriter output, IReadOnlyList<(ProveStep Step, StepOutcome Outcome, TimeSpan Took)> done)
    {
        await output.WriteLineAsync("| Step | Exit | Minutes | What it said |").ConfigureAwait(false);
        await output.WriteLineAsync("|---|---|---|---|").ConfigureAwait(false);
        foreach (var (step, outcome, took) in done)
        {
            await output.WriteLineAsync($"| {step.Name} | {outcome.Exit} | {took.TotalMinutes.ToString("0.0", CultureInfo.InvariantCulture)} | {outcome.Said.Replace("|", "\\|", StringComparison.Ordinal)} |").ConfigureAwait(false);
        }
    }
}

// The steps run for real: bruinet's own commands in this process, the new app started with its bridge for the steps
// that ask it and stopped before any other (a suite's run and the old app's start the apps they need, on the same
// database), the route table's word, and the suite through the proxy.
internal sealed class ProveExecutor(CliIo io, MigrationFolder folder, MigrationSettings? settings, string unit) : IDisposable
{
    private readonly MigrationApps? _apps = settings is null ? null : new MigrationApps(io, settings);
    private readonly RouteSwitch _switch = new();
    private RunningApp? _new;

    public async Task<StepOutcome> RunAsync(ProveStep step, CancellationToken cancel)
    {
        if (!step.NewApp && _new is not null)
        {
            _apps!.Stop(_new);
            _new = null;
        }

        return step.Kind switch
        {
            ProveKind.Switch => _switch.Do(step.Args[0], step.Args[1], TickCommand.CapabilityOf(TickCommand.Work(folder), step.Args[1])?.Units ?? [step.Args[1]]),
            ProveKind.Suite => await SuiteAsync(step.Args[0], step.Head!, cancel).ConfigureAwait(false),
            _ => await BruinetAsync(step, cancel).ConfigureAwait(false),
        };
    }

    public Task<string?> UndoSwitch(CancellationToken cancel) => Task.FromResult(_switch.Undo());

    public void Dispose() => _apps?.Dispose();

    private async Task<StepOutcome> BruinetAsync(ProveStep step, CancellationToken cancel)
    {
        var args = step.Args.ToList();
        if (step.NewApp)
        {
            if (_new is null)
            {
                _new = await _apps!.StartAsync(_apps.App("new"), AppProcess.FreePort(), new AppStart(Bridge: true, Quiet: true), cancel).ConfigureAwait(false);
                if (_new is null)
                {
                    return new(2, "the new app did not start");
                }

                await io.Out.WriteLineAsync($"The new app, started with its bridge on {_new.Url}.").ConfigureAwait(false);
            }

            args = [.. args.Select(arg => arg == ProveCommand.AppPlace ? _new.Url : arg)];
        }

        var errors = new StringWriter();
        var output = new StringWriter();
        var exit = await BruinetCommand.RunAsync([.. args], io with { Out = new Both(io.Out, output), Error = new Both(io.Error, errors) }, cancel).ConfigureAwait(false);
        // A command says its result as its last line on the error stream; one that says it on its output (routes check) by that.
        static string? Last(StringWriter said) => said.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).LastOrDefault();
        var said = Last(errors) ?? Last(output) ?? string.Empty;
        if (step.ReadsCompare && exit is 0 or 1)
        {
            return await CompareAsync(said).ConfigureAwait(false);
        }

        if (exit != 0 || step.Ticks is not { Count: > 0 } ticks)
        {
            return new(exit, said);
        }

        // After a check: the capability, by its own verdicts, or the unit must have the ticks the step names.
        var work = TickCommand.Work(folder);
        var verdicts = (TickCommand.CapabilityOf(work, unit) is null ? work.Verdicts : work.CapabilityVerdicts).Where(verdict => verdict.Unit == unit).ToList();
        var missing = ticks.Select(tick => verdicts.FirstOrDefault(verdict => verdict.Tick.ToString() == tick)).Where(verdict => verdict is null || !verdict.Holds).ToList();
        return missing.Count == 0
            ? new(0, $"{said}; {unit} is {string.Join(" and ", ticks)}")
            : new(1, $"{said}; {unit} is not {string.Join(" and ", ticks)}: " + string.Join("; ", missing.Select(verdict => verdict is null ? "it gets no ticks" : $"{verdict.Tick}: {verdict.Why}")));
    }

    // The compare's verdicts, from the report it wrote: what fails the step is named, a line each.
    private async Task<StepOutcome> CompareAsync(string said)
    {
        var report = ExchangeReportFile.Read(Path.Combine(folder.Root, ExchangeReportFile.Place));
        if (report is null)
        {
            return new(1, $"{said}; it wrote no report");
        }

        var work = TickCommand.Work(folder);
        // Held to its exchanges: a unit whose row says so, and every unit of a capability that has no spec.
        var byExchanges = work.Rows.Where(row => row.ProvenBy.Contains(TickCheck.ExchangesWord, StringComparer.Ordinal)).Select(row => row.Unit)
            .Concat((work.Capabilities ?? []).Where(capability => TickCheck.ProvenBy(capability, work.Evidence) == TickCheck.ExchangesWord).SelectMany(capability => capability.Units)).ToHashSet(StringComparer.Ordinal);
        var known = ExchangeSettings.Read(Path.Combine(folder.Root, ExchangeSettings.FileName), known: false).Settings?.KnownDifferencesFile is { } file && File.Exists(file) ? await File.ReadAllTextAsync(file).ConfigureAwait(false) : string.Empty;
        var failing = CompareVerdicts.Failing([.. report.Rows.Select(row => (row.Exchange, row.Unit, row.Verdict))], byExchanges, known);
        foreach (var line in failing)
        {
            await io.Out.WriteLineAsync("fails    " + line).ConfigureAwait(false);
        }

        var differs = report.Rows.Count(row => row.Verdict == "differs");
        return failing.Count == 0
            ? new(0, differs == 0 ? said : $"{said}; each of the {differs} that differ is of a unit proven by its spec and named by a known difference")
            : new(1, $"{said}; {failing.Count} fail the proof: {string.Join(", ", failing.Take(5).Select(line => line.Split(':')[0]))}{(failing.Count > 5 ? ", ..." : string.Empty)}");
    }

    // The suite through the proxy on one head: its own start reads BRUINET_APP and starts both apps behind the proxy.
    private async Task<StepOutcome> SuiteAsync(string suite, string head, CancellationToken cancel)
    {
        var results = Directory.CreateTempSubdirectory("bruinet-prove").FullName;
        try
        {
            var start = new ProcessStartInfo("dotnet") { WorkingDirectory = io.CurrentDirectory, UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, RedirectStandardInput = true, CreateNoWindow = true };
            foreach (var argument in new[] { "test", suite, "--nologo", "--logger", "trx;LogFileName=proxy.trx", "--results-directory", results })
            {
                start.ArgumentList.Add(argument);
            }

            start.Environment[ParityRun.AppVariable] = "proxy";
            start.Environment.Remove("BRUINET_HEAD");
            if (head != "browser")
            {
                start.Environment["BRUINET_HEAD"] = head;
            }

            using var process = Process.Start(start) ?? throw new InvalidOperationException("Could not start 'dotnet test'.");
            process.StandardInput.Close();
            var output = process.StandardOutput.ReadToEndAsync(cancel);
            var errors = process.StandardError.ReadToEndAsync(cancel);
            await process.WaitForExitAsync(cancel).ConfigureAwait(false);
            var file = Path.Combine(results, "proxy.trx");
            if (!File.Exists(file))
            {
                await io.Out.WriteLineAsync(await output.ConfigureAwait(false) + await errors.ConfigureAwait(false)).ConfigureAwait(false);
                return new(2, $"the suite wrote no results (exit {process.ExitCode})");
            }

            var scenarios = ParityRun.ReadResults(file);
            var failed = scenarios.Where(result => result.Outcome is not ("passed" or "skipped" or "not run")).ToList();
            foreach (var result in failed)
            {
                await io.Out.WriteLineAsync($"{result.Outcome}: {result.Name}{(result.Message is null ? string.Empty : ": " + result.Message)}").ConfigureAwait(false);
            }

            var said = $"{scenarios.Count(result => result.Outcome == "passed")} passed, {scenarios.Count(result => result.Outcome is "skipped" or "not run")} skipped, {failed.Count} failed through the proxy on the {head} head";
            return new(process.ExitCode == 0 && failed.Count == 0 ? 0 : 1, said);
        }
        finally
        {
            Directory.Delete(results, recursive: true);
        }
    }

    // A writer that writes to two.
    private sealed class Both(TextWriter first, TextWriter second) : TextWriter
    {
        public override System.Text.Encoding Encoding => first.Encoding;

        public override void Write(char value)
        {
            first.Write(value);
            second.Write(value);
        }

        public override void Write(string? value)
        {
            first.Write(value);
            second.Write(value);
        }

        public override void WriteLine(string? value)
        {
            first.WriteLine(value);
            second.WriteLine(value);
        }

        public override Task WriteLineAsync(string? value)
        {
            WriteLine(value);
            return Task.CompletedTask;
        }

        public override Task WriteAsync(string? value)
        {
            Write(value);
            return Task.CompletedTask;
        }

        public override void Flush()
        {
            first.Flush();
            second.Flush();
        }
    }
}

// What fails the proof in a compare (AD-061, F-062): an answer that differs from its decided answer, a verdict that is
// no comparison, and an answer that differs from the old app's where its unit is proven by its exchanges or where no
// known difference names the exchange. A page proven by its spec has answers that differ by a known difference, held by
// that difference's test, not by the compare.
internal static class CompareVerdicts
{
    public static IReadOnlyList<string> Failing(IReadOnlyList<(string Exchange, string Unit, string Verdict)> rows, IReadOnlySet<string> provenByExchanges, string knownDifferences)
        => [.. rows.Where(row => row.Verdict is not ("same" or "as decided")).Select(row => row.Verdict != "differs" ? $"{row.Exchange}: {row.Verdict}"
                : provenByExchanges.Contains(row.Unit) ? $"{row.Exchange}: differs, and {row.Unit} is proven by its exchanges"
                : !knownDifferences.Contains($"`{row.Exchange}`", StringComparison.Ordinal) ? $"{row.Exchange}: differs, and no known difference names it"
                : null).OfType<string>()];
}

// The switch of one run: the rows of the route table that it set to `new`, which are the rows a failure takes back. A
// row that was `new` before the run is not this run's: taking it back would send a proven address to the old app.
internal sealed class RouteSwitch
{
    private IReadOnlyList<(string Unit, string Address)> _changed = [];
    private string? _table;

    // Every row of these units set to `new`; `named` is the capability or the unit that was asked for.
    public StepOutcome Do(string table, string named, IReadOnlyList<string> units)
    {
        var (rows, changed) = RouteWords.SetRows(table, units, "new", null);
        (_table, _changed) = (table, changed);
        if (rows == 0)
        {
            return new(1, $"{Path.GetFileName(table)} has no row of {named}");
        }

        return new(0, changed.Count == 0
            ? $"{Path.GetFileName(table)}: the {rows} rows of {named} were `new` already"
            : $"{Path.GetFileName(table)}: {string.Join(", ", changed.Select(RouteWords.Said))} `new`");
    }

    // The rows this run changed set to `old` again, and what to say; null when it changed none.
    public string? Undo()
    {
        if (_table is null || _changed.Count == 0)
        {
            return null;
        }

        var back = RouteWords.SetRows(_table, [.. _changed.Select(row => row.Unit).Distinct(StringComparer.Ordinal)], "old", _changed.ToHashSet()).Changed;
        _changed = [];
        return $"The switch is taken back: {string.Join(", ", back.Select(RouteWords.Said))} `old` again in {Path.GetFileName(_table)}. Run 'bruinet migrate check' after the mend, or the next run of this command does.";
    }
}

// The switch's one word: the App column of the rows of a unit, or of some units, in a route table, and nothing else
// of the file.
internal static class RouteWords
{
    public static (int Rows, IReadOnlyList<string> Changed) Set(string table, string unit, string app)
    {
        var (rows, changed) = SetRows(table, [unit], app, null);
        return (rows, [.. changed.Select(Said)]);
    }

    // A changed row as it is said: its address, or its unit in a table without addresses.
    public static string Said((string Unit, string Address) row) => row.Address.Length > 0 ? $"`{row.Address}`" : row.Unit;

    // The rows of these units set to this app; with `only`, of those the rows at these addresses alone. How many rows
    // the units have, and the rows that changed.
    public static (int Rows, IReadOnlyList<(string Unit, string Address)> Changed) SetRows(string table, IReadOnlyCollection<string> units, string app, IReadOnlySet<(string Unit, string Address)>? only)
    {
        var lines = File.ReadAllText(table).Split('\n');
        int? appColumn = null;
        int? unitColumn = null;
        int? addressColumn = null;
        var rows = 0;
        var changed = new List<(string Unit, string Address)>();
        for (var index = 0; index < lines.Length; index++)
        {
            var line = lines[index];
            if (!line.TrimStart().StartsWith('|'))
            {
                continue;
            }

            var cells = line.Split('|');
            var trimmed = cells.Select(cell => cell.Trim().Trim('`')).ToList();
            if (appColumn is null)
            {
                var app0 = trimmed.FindIndex(cell => cell == "App");
                var unit0 = trimmed.FindIndex(cell => cell == "Unit");
                if (app0 > 0 && unit0 > 0)
                {
                    (appColumn, unitColumn, addressColumn) = (app0, unit0, trimmed.FindIndex(cell => cell == "Address"));
                }

                continue;
            }

            if (cells.Length <= Math.Max(appColumn.Value, unitColumn!.Value) || !units.Contains(trimmed[unitColumn.Value]) || trimmed[appColumn.Value] is not ("old" or "new"))
            {
                continue;
            }

            var row = (trimmed[unitColumn.Value], addressColumn is > 0 ? trimmed[addressColumn.Value] : string.Empty);
            if (only?.Contains(row) == false)
            {
                continue;
            }

            rows++;
            if (trimmed[appColumn.Value] == app)
            {
                continue;
            }

            cells[appColumn.Value] = cells[appColumn.Value].Replace(trimmed[appColumn.Value], app, StringComparison.Ordinal);
            lines[index] = string.Join('|', cells);
            changed.Add(row);
        }

        if (changed.Count > 0)
        {
            File.WriteAllText(table, string.Join('\n', lines));
        }

        return (rows, changed);
    }
}
