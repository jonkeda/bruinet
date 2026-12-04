namespace Bruinet.Migrate.Tests;

/// <summary>
/// Random walks on two apps (<c>TwoAppWalk</c>): the same actions on both from the same start, compared after each.
/// The apps here are two counters, one of them with a fault that only shows after three actions in order.
/// </summary>
public sealed class TwoAppWalkTests
{
    private static readonly IReadOnlyList<WalkAction<Counter>> Actions =
    [
        new("add one", counter => counter.Add()),
        new("double", counter => counter.Double()),
        new("look", counter => counter.Look()),
    ];

    [Fact]
    public void Two_apps_that_do_the_same_agree_on_every_walk_and_each_walk_starts_from_the_start()
    {
        var (old, @new) = (new Counter(), new Counter());

        var result = TwoAppWalk.Run(Actions, old, @new, counter => counter.Start(), options: new WalkOptions { Walks = 40, MaxLength = 7 });

        Assert.True(result.Same, result.ToString());
        Assert.Equal($"40 random walks (seed {result.Seed}): both apps gave the same after every action.", result.ToString());
        // Every walk on every app began with a start, the two apps were walked as often, and no walk was longer than asked.
        Assert.Equal((40, 40), (old.Starts, @new.Starts));
        Assert.InRange(old.MostActions, 1, 7);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("42")]
    [InlineData("7")]
    public void A_fault_that_needs_three_actions_in_order_is_found_and_no_action_of_the_walk_can_go(string? seed)
    {
        var result = TwoAppWalk.Run(Actions, new Counter(), new Counter { Faulty = true }, counter => counter.Start(), options: new WalkOptions { Walks = 500, MaxLength = 12, Seed = seed });

        // There are two shortest walks to this fault (add, add, double and add, double, double), so which one comes
        // out depends on the seed. What is promised: it fails, and with any one action taken away it does not.
        Assert.False(result.Same);
        var walk = result.Failing!.ToList();
        Assert.Equal(3, walk.Count);
        Assert.True(Differs(walk));
        Assert.All(Enumerable.Range(0, walk.Count), gone => Assert.False(Differs([.. walk.Where((_, index) => index != gone)])));
        Assert.Contains("After action 3 (double):", result.Difference, StringComparison.Ordinal);
        Assert.Contains("new: 5", result.Difference, StringComparison.Ordinal);
        Assert.Contains("old: 4", result.Difference, StringComparison.Ordinal);
        Assert.Contains($"The apps differ on a walk of 3 actions (seed {result.Seed}):", result.ToString(), StringComparison.Ordinal);
        Assert.Contains("  3. double", result.ToString(), StringComparison.Ordinal);

        // The seed gives the same walks again: the same walk, found again.
        var again = TwoAppWalk.Run(Actions, new Counter(), new Counter { Faulty = true }, counter => counter.Start(), options: new WalkOptions { Walks = 500, MaxLength = 12, Seed = result.Seed });
        Assert.Equal(result.Failing, again.Failing);
        Assert.Equal(result.Seed, again.Seed);
    }

    [Fact]
    public void What_an_action_shows_can_be_the_same_while_the_data_it_left_differs()
    {
        // Both show "ok" after every action; only one of them stores what was added.
        var actions = new[] { new WalkAction<Counter>("add quietly", counter => { counter.Add(); return "ok"; }) };
        var (old, @new) = (new Counter(), new Counter { Forgets = true });

        var shown = TwoAppWalk.Run(actions, old, @new, counter => counter.Start(), options: new WalkOptions { Walks = 20 });
        var withData = TwoAppWalk.Run(actions, old, @new, counter => counter.Start(), counter => counter.Look(), new WalkOptions { Walks = 20 });

        Assert.True(shown.Same);
        Assert.Equal(["add quietly"], withData.Failing);
        Assert.Contains("new: data: 0", withData.Difference, StringComparison.Ordinal);
        Assert.Contains("old: data: 1", withData.Difference, StringComparison.Ordinal);
        Assert.Contains("on a walk of 1 action (seed", withData.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void What_is_shown_and_the_data_are_two_things_and_cannot_be_taken_for_each_other()
    {
        // One app shows "a" with the data "b", the other shows "a b" with no data: joined as text they would be the same.
        var actions = new[] { new WalkAction<Counter>("show", counter => counter.Forgets ? "a b" : "a") };

        var result = TwoAppWalk.Run(actions, new Counter(), new Counter { Forgets = true }, counter => counter.Start(), counter => counter.Forgets ? string.Empty : " b", new WalkOptions { Walks = 3 });

        Assert.False(result.Same);
    }

    [Fact]
    public void An_action_that_throws_on_one_app_is_a_difference_with_its_walk_and_its_seed()
    {
        // As a page object does when the new page lacks a field.
        var actions = new[]
        {
            new WalkAction<Counter>("add one", counter => counter.Add()),
            new WalkAction<Counter>("fill the title", counter => counter.Faulty ? throw new InvalidOperationException("no element '#title'") : "filled"),
        };

        var result = TwoAppWalk.Run(actions, new Counter(), new Counter { Faulty = true }, counter => counter.Start(), options: new WalkOptions { Walks = 50 });

        Assert.Equal(["fill the title"], result.Failing);
        Assert.Contains("new: threw InvalidOperationException: no element '#title'", result.Difference, StringComparison.Ordinal);
        Assert.Contains("old: filled", result.Difference, StringComparison.Ordinal);
        Assert.False(string.IsNullOrEmpty(result.Seed));
    }

    [Fact]
    public void An_action_that_throws_on_both_apps_fails_the_run_because_nothing_was_compared()
    {
        // As the plain HTML head does for a button with a script: refused on both apps alike, which is not parity.
        var actions = new[]
        {
            new WalkAction<Counter>("add one", counter => counter.Add()),
            new WalkAction<Counter>("delete", _ => throw new NotSupportedException("needs a browser")),
        };

        var result = TwoAppWalk.Run(actions, new Counter(), new Counter(), counter => counter.Start(), options: new WalkOptions { Walks = 50 });

        Assert.Equal(["delete"], result.Failing);
        Assert.Contains("Action 1 (delete) could be done on neither app, so nothing was compared", result.Difference, StringComparison.Ordinal);
        Assert.Contains("both: threw NotSupportedException: needs a browser", result.Difference, StringComparison.Ordinal);
    }

    [Fact]
    public void A_difference_that_is_gone_when_walked_again_is_said_to_come_from_outside_the_walk()
    {
        // The new app differs the first time it is asked and never again: a clock, or what another run left.
        var asked = 0;
        var actions = new[] { new WalkAction<Counter>("look", counter => counter.Faulty && asked++ == 0 ? "once" : "same") };

        var result = TwoAppWalk.Run(actions, new Counter(), new Counter { Faulty = true }, counter => counter.Start(), options: new WalkOptions { Walks = 5, MaxLength = 4 });

        Assert.False(result.Same);
        Assert.StartsWith("It did not differ when walked again", result.Difference, StringComparison.Ordinal);
        Assert.Contains("new: once", result.Difference, StringComparison.Ordinal);
    }

    [Fact]
    public void A_start_that_fails_says_so_with_the_seed()
    {
        var failed = Assert.Throws<InvalidOperationException>(() =>
            TwoAppWalk.Run(Actions, new Counter(), new Counter(), _ => throw new TimeoutException("the reset did not answer"), options: new WalkOptions { Seed = "11" }));

        Assert.Contains("could not be put at the start of a walk (seed 11): the reset did not answer", failed.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_run_that_would_walk_nothing_is_refused()
    {
        Counter One() => new();

        Assert.Throws<ArgumentException>(() => TwoAppWalk.Run<Counter>([], One(), One(), counter => counter.Start()));
        Assert.Throws<ArgumentOutOfRangeException>(() => TwoAppWalk.Run(Actions, One(), One(), counter => counter.Start(), options: new WalkOptions { Walks = 0 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => TwoAppWalk.Run(Actions, One(), One(), counter => counter.Start(), options: new WalkOptions { MaxLength = 0 }));
        Assert.Contains("The seed is 'abc'", Assert.Throws<ArgumentException>(() => TwoAppWalk.Run(Actions, One(), One(), counter => counter.Start(), options: new WalkOptions { Seed = "abc" })).Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_long_page_is_shown_around_where_it_differs_and_not_whole()
    {
        var page = new string('a', 300);
        var actions = new[] { new WalkAction<Counter>("open", counter => page + (counter.Faulty ? "X" : "Y") + page) };

        var result = TwoAppWalk.Run(actions, new Counter(), new Counter { Faulty = true }, counter => counter.Start(), options: new WalkOptions { Walks = 1, MaxLength = 1 });

        var lines = result.Difference!.Split(Environment.NewLine);
        Assert.Equal("  new: …" + new string('a', 60) + "X" + new string('a', 139) + "…", lines[1]);
        Assert.Equal("  old: …" + new string('a', 60) + "Y" + new string('a', 139) + "…", lines[2]);
    }

    private static bool Differs(IReadOnlyList<string> names)
    {
        var (old, @new) = (new Counter(), new Counter { Faulty = true });
        old.Start();
        @new.Start();
        return names.Any(name => Actions.Single(action => action.Name == name).Do(old) != Actions.Single(action => action.Name == name).Do(@new));
    }

    private sealed class Counter
    {
        private int _value;
        private int _actions;

        public bool Faulty { get; init; }

        public bool Forgets { get; init; }

        public int Starts { get; private set; }

        public int MostActions { get; private set; }

        public void Start()
        {
            (_value, _actions) = (0, 0);
            Starts++;
        }

        public string Add()
        {
            _value += Forgets ? 0 : 1;
            return Look();
        }

        // The fault: doubling two gives five.
        public string Double()
        {
            _value = Faulty && _value == 2 ? 5 : _value * 2;
            return Look();
        }

        public string Look()
        {
            MostActions = Math.Max(MostActions, ++_actions);
            return _value.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }
    }
}
