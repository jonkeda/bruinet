using System.Runtime.CompilerServices;
using Bruinet.Bdd.Runner;
using Xunit;

namespace Bruinet.Uat.Scripts.Tests;

/// <summary>A page object of the fake suite: a list with a count.</summary>
public sealed class TodoListPage
{
    /// <summary>How many todos the list shows.</summary>
    public int Count { get; set; } = 3;
}

/// <summary>An open scenario without an app: one page, opened by type, read as one control.</summary>
public sealed class FakeScope : IUatScriptScope
{
    public List<string> Opened { get; } = [];

    public TodoListPage List { get; } = new();

    public IReadOnlyList<Type> PageTypes => [typeof(TodoListPage)];

    public object Fixture => this;

    public IServiceProvider? Services => null;

    public object? Current { get; private set; }

    public object Open(Type pageType)
    {
        Opened.Add(pageType.Name);
        return Current = pageType == typeof(TodoListPage) ? List : throw new InvalidOperationException($"{pageType.Name} is no page of the suite.");
    }

    public object Get(Type pageType) => Current = List;

    /// <summary>The steps it was asked to run, with whether as a state.</summary>
    public List<(string Text, bool State)> Steps { get; } = [];

    /// <summary>The step that fails, when one should.</summary>
    public string? Failing { get; set; }

    public Task<UatScriptStep> StepAsync(string text, bool state, CancellationToken cancellationToken)
    {
        Steps.Add((text, state));
        return Task.FromResult(text == Failing ? new UatScriptStep(text, "failed", "The list is empty.") : new UatScriptStep(text, "passed", null));
    }

    public BddRunnerPageState? Read(object page)
        => page is TodoListPage list ? new BddRunnerPageState("Todo List", [new BddRunnerControlState("Count", "Label", true, list.Count.ToString(System.Globalization.CultureInfo.InvariantCulture), null)], null) : null;
}

/// <summary>A script runs in the open scenario: its result, output, failures, timeout and its unloaded assembly.</summary>
public sealed class ScriptRunnerTests
{
    private readonly FakeScope _scope = new();

    private Task<BddRunnerScriptResult> RunAsync(string code, double timeoutSeconds = 30, IReadOnlyDictionary<string, string>? args = null, CancellationToken cancellationToken = default)
        => new ScriptRunner().RunAsync(new BddRunnerScript(code, null, args, timeoutSeconds), _scope, cancellationToken);

    [Fact]
    public async Task The_last_expression_is_the_result_as_JSON_and_the_console_is_kept()
    {
        var ran = await RunAsync("""
            Console.WriteLine("looking");
            new { Name = "Hours", Rows = new[] { 1, 2 }, At = Args["at"] }
            """, args: new Dictionary<string, string> { ["at"] = "acc" });

        Assert.True(ran.Status == "passed", ran.Message);
        Assert.Equal("""{"Name":"Hours","Rows":[1,2],"At":"acc"}""", ran.Result);
        Assert.Equal("looking" + Environment.NewLine, ran.Output);
    }

    [Fact]
    public async Task A_page_opened_by_type_is_the_suites_and_a_returned_page_is_its_controls()
    {
        var ran = await RunAsync("""
            var list = Pages.Open<Bruinet.Uat.Scripts.Tests.TodoListPage>();
            list.Count = 5;
            list
            """);

        Assert.Equal("passed", ran.Status);
        Assert.Equal(["TodoListPage"], _scope.Opened);
        Assert.Null(ran.Result);
        var control = Assert.Single(ran.Page!.Controls);
        Assert.Equal(("Todo List", "Count", "5"), (ran.Page.Page, control.Name, control.Value));
    }

    [Fact]
    public async Task An_object_that_is_not_data_is_its_text_and_its_getters_are_not_read()
    {
        var ran = await RunAsync("new Bruinet.Uat.Scripts.Tests.Touchy()");

        Assert.Equal("passed", ran.Status);
        Assert.Equal("\"a touchy object\"", ran.Result);
        Assert.False(Touchy.Read);
    }

    [Fact]
    public async Task Fail_ends_the_run_as_failed_with_its_reason()
    {
        var ran = await RunAsync("""Fail("3 rows were left over");""");

        Assert.Equal(("failed", "3 rows were left over"), (ran.Status, ran.Message));
    }

    [Fact]
    public async Task An_exception_names_its_type_and_the_scripts_line()
    {
        var ran = await RunAsync("var a = 1;\nthrow new InvalidOperationException(\"no rows\");\n");

        Assert.Equal("failed", ran.Status);
        Assert.StartsWith("InvalidOperationException: no rows", ran.Message, StringComparison.Ordinal);
        Assert.Contains("line 2", ran.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_script_that_does_not_compile_is_an_error_with_its_diagnostics()
    {
        var ran = await RunAsync("Pages.Open<NoSuchPage>()");

        Assert.Equal("error", ran.Status);
        Assert.Contains(ran.Diagnostics, each => each.Contains("CS0246", StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_script_that_runs_too_long_is_timed_out()
    {
        var ran = await RunAsync("await Task.Delay(Timeout.Infinite, CancellationToken);", timeoutSeconds: 1);

        Assert.Equal("timedOut", ran.Status);
    }

    [Fact]
    public async Task A_cancel_ends_it_as_canceled()
    {
        using var cancel = new CancellationTokenSource(TimeSpan.FromMilliseconds(300));

        var ran = await RunAsync("await Task.Delay(Timeout.Infinite, CancellationToken);", cancellationToken: cancel.Token);

        Assert.Equal("canceled", ran.Status);
    }

    [Fact]
    public async Task Step_runs_a_Given_or_When_with_its_values_and_the_answer_lists_it()
    {
        var ran = await RunAsync("""
            Step("Given the list has {count} items", 3);
            Step("When I sync");
            """);

        Assert.True(ran.Status == "passed", ran.Message);
        Assert.Equal([("Given the list has 3 items", false), ("When I sync", false)], _scope.Steps);
        Assert.Equal(["Given the list has 3 items: passed", "When I sync: passed"], ran.Steps);
    }

    [Theory]
    [InlineData("Then the list has 3 items", "checks the app")]
    [InlineData("And I sync", "Given or When")]
    [InlineData("I sync", "Given or When")]
    [InlineData("When I sync\nWhen I sync again", "one phrase")]
    [InlineData("When I book {hours} hours", "{hours}")]
    public async Task Step_refuses_what_is_not_one_Given_or_When(string text, string why)
    {
        // The text as a C# literal in the script: its line break written as \n.
        var ran = await RunAsync($"Step(\"{text.Replace("\n", "\\n", StringComparison.Ordinal)}\");");

        Assert.Equal("failed", ran.Status);
        Assert.Contains(why, ran.Message, StringComparison.Ordinal);
        Assert.Empty(_scope.Steps);
    }

    [Fact]
    public async Task A_failed_step_fails_the_script_with_the_steps_message()
    {
        _scope.Failing = "When I sync";

        var ran = await RunAsync("""Step("When I sync"); 1""");

        Assert.Equal("failed", ran.Status);
        Assert.Equal("The step 'When I sync' failed: The list is empty.", ran.Message);
        Assert.Equal(["When I sync: failed"], ran.Steps);
    }

    [Fact]
    public async Task State_asks_for_a_declared_state_as_a_Given()
    {
        var ran = await RunAsync("""State("the list has {count} items", 3);""");

        Assert.True(ran.Status == "passed", ran.Message);
        Assert.Equal([("Given the list has 3 items", true)], _scope.Steps);
    }

    [Fact]
    public async Task The_scripts_assembly_is_unloaded_after_its_run()
    {
        for (var run = 0; run < 100; run++)
        {
            var ran = await RunAsync($"record Row(int Number); new Row({run})");
            Assert.True(ran.Status == "passed", ran.Message);
        }

        Assert.False(StillAlive(), "The newest script's load context was not unloaded.");
    }

    // Alive after collections: something still holds the script's assembly.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool StillAlive()
    {
        for (var attempt = 0; attempt < 10 && ScriptRunner.LastContext!.IsAlive; attempt++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }

        return ScriptRunner.LastContext!.IsAlive;
    }
}

/// <summary>An object whose getter would reach the app: a result must not read it.</summary>
public sealed class Touchy
{
    /// <summary>Whether <see cref="Rows"/> was read.</summary>
    public static bool Read { get; private set; }

    /// <summary>A getter that would look up elements.</summary>
    public int Rows
    {
        get
        {
            Read = true;
            return 0;
        }
    }

    /// <inheritdoc />
    public override string ToString() => "a touchy object";
}
