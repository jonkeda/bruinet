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
    /// <summary>How many random walks are tried.</summary>
    public int Walks { get; set; } = 50;

    /// <summary>The most actions in one walk.</summary>
    public int MaxLength { get; set; } = 10;

    /// <summary>The seed a failing run printed, to walk the same walks again; random when null.</summary>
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
        ? string.Create(CultureInfo.InvariantCulture, $"{Walks} random walks: both apps gave the same after every action.")
        : $"The apps differ on a walk of {Failing!.Count.ToString(CultureInfo.InvariantCulture)} actions (seed {Seed}):{Environment.NewLine}"
          + string.Join(Environment.NewLine, Failing.Select((name, index) => string.Create(CultureInfo.InvariantCulture, $"  {index + 1}. {name}")))
          + Environment.NewLine + Difference;
}

/// <summary>
/// Random walks on two apps: sequences of a suite's own actions, done on the old app and on the new one from the same
/// start, and compared after every action. Nobody writes an expected answer: the old app is the oracle. A walk on
/// which the apps differ is made as short as it can be, and comes with its seed.
/// </summary>
public static class TwoAppWalk
{
    /// <summary>
    /// Tries random walks over <paramref name="actions"/>. Before each walk on each app, <paramref name="start"/> puts
    /// that app in the state every walk starts from; after each action, what the action gave and what
    /// <paramref name="data"/> reads (the rows the app left, when given) must be the same on both.
    /// </summary>
    /// <exception cref="ArgumentException">There is no action to walk with.</exception>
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

        string? difference = null;
        bool Agrees(int[] walk)
        {
            var seen = new[] { old, @new }.Select(app => Walk(actions, walk, app, start, data)).ToArray();
            var at = Enumerable.Range(0, walk.Length).Cast<int?>().FirstOrDefault(index => seen[0][index!.Value] != seen[1][index.Value]);
            if (at is null)
            {
                return true;
            }

            difference = string.Create(CultureInfo.InvariantCulture, $"After action {at.Value + 1} ({actions[walk[at.Value]].Name}):{Environment.NewLine}  new: {Short(seen[1][at.Value], seen[0][at.Value])}{Environment.NewLine}  old: {Short(seen[0][at.Value], seen[1][at.Value])}");
            return false;
        }

        // The walks come from the seed and from nothing else, so a seed gives the same walks again. One walk at a
        // time: both apps of a migration are on one database.
        var seed = options.Seed is { Length: > 0 } given
            ? int.TryParse(given, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) ? parsed : throw new ArgumentException($"The seed is '{given}'; it is the number a failing run printed.", nameof(options))
            : Random.Shared.Next();
        var random = new Random(seed);
        for (var walked = 0; walked < options.Walks; walked++)
        {
            var walk = Enumerable.Range(0, random.Next(1, Math.Max(1, options.MaxLength) + 1)).Select(_ => random.Next(actions.Count)).ToArray();
            if (!Agrees(walk))
            {
                var shortest = Shortest(walk, candidate => !Agrees(candidate));
                // The difference that is told is the shortest walk's own.
                Agrees(shortest);
                return new WalkResult(options.Walks, [.. shortest.Select(index => actions[index].Name)], difference, seed.ToString(CultureInfo.InvariantCulture));
            }
        }

        return new WalkResult(options.Walks, null, null, seed.ToString(CultureInfo.InvariantCulture));
    }

    // A failing walk made as short as it can be by leaving actions out: first whole halves, then one at a time, for as
    // long as a shorter walk still fails. What is left fails, and fails no more with any one action taken away.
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

    // What an app gives after each action of a walk, from the start.
    private static List<string> Walk<TApp>(IReadOnlyList<WalkAction<TApp>> actions, int[] walk, TApp app, Action<TApp> start, Func<TApp, string>? data)
    {
        start(app);
        return [.. walk.Select(index => actions[index].Do(app) + (data is null ? string.Empty : Environment.NewLine + "data: " + data(app)))];
    }

    // The text around where two differ, so that a page of markup is not printed whole.
    private static string Short(string text, string other)
    {
        var at = 0;
        while (at < text.Length && at < other.Length && text[at] == other[at])
        {
            at++;
        }

        var from = Math.Max(0, at - 60);
        var part = text[from..Math.Min(text.Length, at + 140)].ReplaceLineEndings(" ");
        return (from > 0 ? "…" : string.Empty) + part + (at + 140 < text.Length ? "…" : string.Empty);
    }
}
