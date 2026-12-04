using System.Globalization;

namespace Bruinet.Migrate;

/// <summary>One thing a walk can do on an app: its words, and what doing it gives to compare.</summary>
/// <typeparam name="TApp">What the suite does an action on: a page context of one app, as a rule.</typeparam>
public sealed class WalkAction<TApp>(string name, Func<TApp, string> @do)
{
    /// <summary>The action in words.</summary>
    public string Name { get; } = name;

    /// <summary>Does it on one app, and gives what is seen afterwards.</summary>
    public Func<TApp, string> Do { get; } = @do;
}

/// <summary>How many walks, and how long.</summary>
public sealed class WalkOptions
{
    /// <summary>How many random walks are tried; at least one.</summary>
    public int Walks { get; set; } = 50;

    /// <summary>The most actions in one walk; at least one.</summary>
    public int MaxLength { get; set; } = 10;

    /// <summary>The seed a run printed, to walk the same walks again; random when null.</summary>
    public string? Seed { get; set; }
}

/// <summary>What a run of walks found.</summary>
public sealed class WalkResult(int walks, IReadOnlyList<string>? failing, string? difference, string? seed)
{
    /// <summary>How many walks were asked for.</summary>
    public int Walks { get; } = walks;

    /// <summary>The shortest walk found on which the apps differ, by its actions' names; null when none did.</summary>
    public IReadOnlyList<string>? Failing { get; } = failing;

    /// <summary>Where that walk differs: after which action, and what each app gave.</summary>
    public string? Difference { get; } = difference;

    /// <summary>The seed of the run: given back in <see cref="WalkOptions.Seed"/> it gives the same walks.</summary>
    public string? Seed { get; } = seed;

    /// <summary>Whether both apps gave the same after every action of every walk.</summary>
    public bool Same => Failing is null;

    /// <summary>The result in words: one line when the apps agree, the failing walk and where it differs otherwise.</summary>
    public override string ToString() => Same
        ? string.Create(CultureInfo.InvariantCulture, $"{Walks} random {(Walks == 1 ? "walk" : "walks")} (seed {Seed}): both apps gave the same after every action.")
        : $"The apps differ on a walk of {Failing!.Count.ToString(CultureInfo.InvariantCulture)} {(Failing.Count == 1 ? "action" : "actions")} (seed {Seed}):{Environment.NewLine}"
          + string.Join(Environment.NewLine, Failing.Select((name, index) => string.Create(CultureInfo.InvariantCulture, $"  {index + 1}. {name}")))
          + Environment.NewLine + Difference;
}

/// <summary>
/// Random walks on two apps: sequences of a suite's own actions, done on the old app and on the new one from the same
/// start, and compared after every action. Nobody writes an expected answer: the old app is the oracle. A walk on
/// which the apps differ is made as short as it can be, and comes with the seed of its run.
/// </summary>
public static class TwoAppWalk
{
    /// <summary>
    /// Tries random walks over <paramref name="actions"/>. Before each walk on each app, <paramref name="start"/> puts
    /// that app in the state every walk starts from; after each action, what the action gave and what
    /// <paramref name="data"/> reads (the rows the app left, when given) must be the same on both. An action that
    /// throws on one app is what that app gave: a page object that finds no field is a difference like any other.
    /// An action that throws on both apps fails the run too: it was done on neither, so nothing was compared.
    /// </summary>
    /// <exception cref="ArgumentException">There is no action to walk with, or the seed is no number.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Fewer than one walk, or a walk of fewer than one action: a run that walks nothing cannot fail.</exception>
    /// <exception cref="InvalidOperationException">An app could not be put at the start; the message says the seed.</exception>
    public static WalkResult Run<TApp>(
        IReadOnlyList<WalkAction<TApp>> actions,
        TApp old,
        TApp @new,
        Action<TApp> start,
        Func<TApp, string>? data = null,
        WalkOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(actions);
        ArgumentNullException.ThrowIfNull(start);
        options ??= new WalkOptions();
        if (actions.Count == 0)
        {
            throw new ArgumentException("A walk needs at least one action.", nameof(actions));
        }

        ArgumentOutOfRangeException.ThrowIfLessThan(options.Walks, 1, nameof(options));
        ArgumentOutOfRangeException.ThrowIfLessThan(options.MaxLength, 1, nameof(options));

        // The walks come from the seed and from nothing else, so a seed gives the same walks again.
        var seed = options.Seed is { Length: > 0 } given
            ? int.TryParse(given, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) ? parsed : throw new ArgumentException($"The seed is '{given}'; it is the number a run printed.", nameof(options))
            : Random.Shared.Next();
        var said = seed.ToString(CultureInfo.InvariantCulture);

        // Where the apps differ on a walk; null when they agree. One walk at a time: both apps of a migration are on
        // one database.
        string? Differs(int[] walk)
        {
            var seen = new[] { old, @new }.Select(app => Walk(actions, walk, app, start, data, said)).ToArray();
            var at = Enumerable.Range(0, walk.Length).Cast<int?>().FirstOrDefault(index => seen[0][index!.Value] != seen[1][index.Value] || seen[0][index.Value].Threw);
            return at is null
                ? null
                : seen[0][at.Value] == seen[1][at.Value]
                ? string.Create(CultureInfo.InvariantCulture, $"Action {at.Value + 1} ({actions[walk[at.Value]].Name}) could be done on neither app, so nothing was compared: the action is the suite's to mend.{Environment.NewLine}  both: {seen[0][at.Value].Shown}")
                : string.Create(CultureInfo.InvariantCulture, $"After action {at.Value + 1} ({actions[walk[at.Value]].Name}):{Environment.NewLine}  new: {Short(seen[1][at.Value], seen[0][at.Value])}{Environment.NewLine}  old: {Short(seen[0][at.Value], seen[1][at.Value])}");
        }

        var random = new Random(seed);
        for (var walked = 0; walked < options.Walks; walked++)
        {
            var walk = Enumerable.Range(0, random.Next(1, options.MaxLength + 1)).Select(_ => random.Next(actions.Count)).ToArray();
            if (Differs(walk) is not { } first)
            {
                continue;
            }

            // Walked once more before it is made shorter: a difference that is gone the second time comes from
            // something outside the walk (a clock, another process), and shortening it would say nothing.
            if (Differs(walk) is not { } again)
            {
                return new WalkResult(options.Walks, Names(actions, walk), "It did not differ when walked again: something outside the walk differs between the two apps (a clock, what another run left). The first time:" + Environment.NewLine + first, said);
            }

            var difference = again;
            var shortest = Shortest(walk, candidate =>
            {
                if (Differs(candidate) is not { } found)
                {
                    return false;
                }

                difference = found;
                return true;
            });
            return new WalkResult(options.Walks, Names(actions, shortest), difference, said);
        }

        return new WalkResult(options.Walks, null, null, said);
    }

    private static string[] Names<TApp>(IReadOnlyList<WalkAction<TApp>> actions, int[] walk) => [.. walk.Select(index => actions[index].Name)];

    // A failing walk made as short as it can be by leaving actions out: first whole halves, then one at a time, for as
    // long as a shorter walk still fails. What is left fails, and fails no more with any one action taken away. It
    // need not be the shortest failing walk there is.
    private static int[] Shortest(int[] walk, Func<int[], bool> fails)
    {
        for (var size = Math.Max(1, walk.Length / 2); size >= 1;)
        {
            var shorter = Enumerable.Range(0, walk.Length - size + 1)
                .Select(from => walk.Where((_, index) => index < from || index >= from + size).ToArray())
                .FirstOrDefault(candidate => candidate.Length > 0 && fails(candidate));
            if (shorter is not null)
            {
                walk = shorter;
                size = Math.Min(size, Math.Max(1, walk.Length / 2));
            }
            else if (size == 1)
            {
                break;
            }
            else
            {
                size /= 2;
            }
        }

        return walk;
    }

    // What an app gives after each action of a walk, from the start: what the action shows and the data, as a pair.
    private static List<(string Shown, string Data, bool Threw)> Walk<TApp>(IReadOnlyList<WalkAction<TApp>> actions, int[] walk, TApp app, Action<TApp> start, Func<TApp, string>? data, string seed)
    {
        try
        {
            start(app);
        }
        catch (Exception exception)
        {
            throw new InvalidOperationException($"An app could not be put at the start of a walk (seed {seed}): {exception.Message}", exception);
        }

        return [.. walk.Select(index =>
        {
            var (shown, threw) = Done(actions[index], app);
            return (shown, data is null ? string.Empty : data(app), threw);
        })];
    }

    // What the action gave, or that it threw: a missing control on one app is a difference between the apps.
    private static (string Shown, bool Threw) Done<TApp>(WalkAction<TApp> action, TApp app)
    {
        try
        {
            return (action.Do(app), false);
        }
        catch (Exception exception)
        {
            return ($"threw {exception.GetType().Name}: {exception.Message}", true);
        }
    }

    // The part around where two differ, so that a page of markup is not printed whole.
    private static string Short((string Shown, string Data, bool Threw) seen, (string Shown, string Data, bool Threw) other)
    {
        var (text, against) = seen.Shown != other.Shown ? (seen.Shown, other.Shown) : ("data: " + seen.Data, "data: " + other.Data);
        var at = 0;
        while (at < text.Length && at < against.Length && text[at] == against[at])
        {
            at++;
        }

        var from = Math.Max(0, at - 60);
        var part = text[from..Math.Min(text.Length, at + 140)].ReplaceLineEndings(" ");
        return (from > 0 ? "…" : string.Empty) + part + (at + 140 < text.Length ? "…" : string.Empty);
    }
}
