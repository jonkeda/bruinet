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

        var result = TwoAppWalk.Run(Actions, old, @new, counter => counter.Start(), options: new WalkOptions { Walks = 40 });

        Assert.True(result.Same, result.ToString());
        Assert.Equal("40 random walks: both apps gave the same after every action.", result.ToString());
        // Every walk on every app began with a start, and the two apps were walked as often.
        Assert.Equal((40, 40), (old.Starts, @new.Starts));
    }

    [Fact]
    public void A_fault_that_needs_three_actions_in_order_is_found_and_made_as_short_as_it_can_be()
    {
        var (old, @new) = (new Counter(), new Counter { Faulty = true });

        var result = TwoAppWalk.Run(Actions, old, @new, counter => counter.Start(), options: new WalkOptions { Walks = 500, MaxLength = 12 });

        Assert.False(result.Same);
        Assert.Equal(["add one", "add one", "double"], result.Failing);
        Assert.Contains("After action 3 (double):", result.Difference, StringComparison.Ordinal);
        Assert.Contains("new: 5", result.Difference, StringComparison.Ordinal);
        Assert.Contains("old: 4", result.Difference, StringComparison.Ordinal);
        Assert.Contains("The apps differ on a walk of 3 actions (seed ", result.ToString(), StringComparison.Ordinal);
        Assert.Contains("  3. double", result.ToString(), StringComparison.Ordinal);

        // The seed gives the same walks again: the same fault, found again.
        Assert.False(string.IsNullOrEmpty(result.Seed));
        var again = TwoAppWalk.Run(Actions, new Counter(), new Counter { Faulty = true }, counter => counter.Start(), options: new WalkOptions { Walks = 500, MaxLength = 12, Seed = result.Seed });
        Assert.Equal(result.Failing, again.Failing);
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
        Assert.Contains("data: 0", withData.Difference, StringComparison.Ordinal);
    }

    [Fact]
    public void A_walk_needs_an_action()
        => Assert.Throws<ArgumentException>(() => TwoAppWalk.Run<Counter>([], new Counter(), new Counter(), counter => counter.Start()));

    private sealed class Counter
    {
        private int _value;

        public bool Faulty { get; init; }

        public bool Forgets { get; init; }

        public int Starts { get; private set; }

        public void Start()
        {
            _value = 0;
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

        public string Look() => _value.ToString(System.Globalization.CultureInfo.InvariantCulture);
    }
}
