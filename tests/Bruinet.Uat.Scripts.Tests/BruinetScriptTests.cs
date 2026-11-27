using Bruinet.Bdd;
using Xunit;

namespace Bruinet.Uat.Scripts.Tests;

/// <summary>
/// A script as a program of its own (<c>dotnet run cleanup.cs</c>, the scripts design's step 7): the suite opened in this
/// process as the runner opens it, with the globals a .csx has.
/// </summary>
public sealed class BruinetScriptTests : IDisposable
{
    private readonly string _suite = Directory.CreateTempSubdirectory("bruinet-inprocess-").FullName;

    public BruinetScriptTests()
    {
        Directory.CreateDirectory(Path.Combine(_suite, "Features"));
        File.WriteAllText(Config, $"""
            # UAT Config

            ## Runtime

            | Field | Value |
            | --- | --- |
            | Target | MAUI |
            | Fixture | {nameof(InProcessFixture)} |

            ## Assemblies

            | Kind | Assembly |
            | --- | --- |
            | Pages | {typeof(InProcessFixture).Assembly.Location} |
            """);
    }

    private string Config => Path.Combine(_suite, "bdd.config.md");

    public void Dispose() => Directory.Delete(_suite, recursive: true);

    [Fact]
    public void Open_GivesTheSuitesPagesAndSteps_InThisProcess_AndDisposeEndsTheFixture()
    {
        InProcessFixture fixture;
        using (var app = BruinetScript.Open(Config, args: new Dictionary<string, string> { ["where"] = "acc" }))
        {
            var page = app.Pages.Open<InProcessListPage>();
            app.Step("Given the list gains an item");
            app.Step("When the list gains an item");

            fixture = (InProcessFixture)app.Fixture!;
            Assert.Equal((3, 2, "acc"), (page.Items.Count, fixture.Gained, app.Args["where"]));
            Assert.Same(page, app.Pages.Current);
        }

        Assert.True(fixture.Disposed);
        Assert.Empty(Directory.EnumerateFiles(_suite, "*.feature.md", SearchOption.AllDirectories));
        Assert.Null(Environment.GetEnvironmentVariable("BRUINET_SUITE_SOURCE"));
        Assert.Null(Environment.GetEnvironmentVariable("BRUINET_BUILT_OUTPUT"));
    }

    [Fact]
    public void Open_WithAState_StartsFromIt_AndANoneStateIsRefused()
    {
        using (var app = BruinetScript.Open(Config, state: "the list holds 4 items"))
        {
            Assert.Equal(4, ((InProcessFixture)app.Fixture!).Gained);
        }

        var refused = Assert.Throws<InvalidOperationException>(() => BruinetScript.Open(Config, state: "the list gains an item"));
        Assert.Contains("no declared state", refused.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Pairs_ReadsAProgramsCommandLine_AsArgs()
    {
        Assert.Equal(new Dictionary<string, string> { ["where"] = "acc", ["a"] = "b=c" }, BruinetScript.Pairs(["where=acc", "a=b=c"]));
        Assert.Throws<ArgumentException>(() => BruinetScript.Pairs(["acc"]));
    }

    [Fact]
    public void Step_KeepsItsLimits_AsInAScript()
    {
        using var app = BruinetScript.Open(Config);

        var then = Assert.Throws<ArgumentException>(() => app.Step("Then the list has gained 0 items"));
        Assert.Contains("checks the app", then.Message, StringComparison.Ordinal);
    }
}

/// <summary>The fixture a program opens: no app, one page, steps that count, a state, and whether it was ended.</summary>
public sealed class InProcessFixture : IDisposable
{
    /// <summary>The list page, as a suite's fixture holds its pages.</summary>
    public InProcessListPage ListPage { get; } = new();

    /// <summary>How many items the list gained.</summary>
    public int Gained { get; private set; }

    /// <summary>Whether the fixture was ended.</summary>
    public bool Disposed { get; private set; }

    [BddGiven("the list gains an item")]
    [BddWhen("the list gains an item")]
    public void Gain() => Gained++;

    [BddState("the list holds {count} items")]
    public void Holds(int count) => Gained = count;

    [BddThen("the list has gained {count} items")]
    public void HasGained(int count) => Assert.Equal(count, Gained);

    /// <inheritdoc />
    public void Dispose() => Disposed = true;
}

/// <summary>A page with three items.</summary>
public sealed class InProcessListPage
{
    /// <summary>The list's items.</summary>
    public IReadOnlyList<string> Items { get; } = ["milk", "eggs", "bread"];
}
