using System.Diagnostics;

namespace Bruinet.Core.Recording;

/// <summary>
/// The pause a recording asks of each action, so a video shows what the test did: a list that
/// opens is seen open, three actions in one step are three things. An action takes at least
/// <see cref="Pause"/>; one that took longer waits nothing more. An action that runs another is
/// paced once. With no recording, <see cref="Pause"/> is null and an action costs a null check
/// (AD-024: a run that does not record pays nothing).
/// </summary>
/// <remarks>
/// Scenes in two collections can record at once and end in either order, so each scene's pause
/// is kept until that scene ends, and the longest of those in force holds.
/// </remarks>
public static class ActionPacing
{
    private static readonly object Gate = new();

    // The pauses of the scenes recording now; the longest is copied to _pauseTicks for the reads.
    private static readonly List<Scope> Active = [];
    private static long _pauseTicks;
    private static long _typingTicks;
    private static long _leadTicks;

    [ThreadStatic]
    private static int _depth;

    /// <summary>The least time an action takes while a video records; null when none does.</summary>
    public static TimeSpan? Pause => Volatile.Read(ref _pauseTicks) is > 0 and var ticks ? TimeSpan.FromTicks(ticks) : null;

    /// <summary>
    /// The time an action waits before it runs when its control had to be scrolled to, while a video
    /// records: the picture shows the control before it is acted on. Null when no recording asks for it,
    /// and inside an action that another action runs.
    /// </summary>
    public static TimeSpan? Lead => _depth <= 1 && Volatile.Read(ref _leadTicks) is > 0 and var ticks ? TimeSpan.FromTicks(ticks) : null;

    /// <summary>The longest a text takes to be typed, however long it is: a long text is typed faster.</summary>
    public static readonly TimeSpan LongestTyping = TimeSpan.FromSeconds(4);

    /// <summary>The time a typed character takes while a scene records with typing; null when text is set at once.</summary>
    public static TimeSpan? Typing => Volatile.Read(ref _typingTicks) is > 0 and var ticks ? TimeSpan.FromTicks(ticks) : null;

    /// <summary>How long <see cref="Type"/> takes over a text now: zero when nothing records with typing.</summary>
    /// <param name="text">The text.</param>
    public static TimeSpan TypingTime(string? text)
    {
        if (Typing is not { } rate || string.IsNullOrEmpty(text))
        {
            return TimeSpan.Zero;
        }

        var steps = new System.Globalization.StringInfo(text).LengthInTextElements - 1;
        var whole = TimeSpan.FromTicks(rate.Ticks * Math.Max(0, steps));
        return whole < LongestTyping ? whole : LongestTyping;
    }

    /// <summary>
    /// Writes a text as a person types it while a scene records with typing: <paramref name="write"/>
    /// is given the text so far after each character, a character every <see cref="Typing"/>. No
    /// keyboard is used: it is the same write, more often. Otherwise the text is written once.
    /// </summary>
    /// <param name="text">The text to enter; null is the empty text.</param>
    /// <param name="write">Sets the control's whole text.</param>
    public static void Type(string? text, Action<string> write)
    {
        ArgumentNullException.ThrowIfNull(write);
        text ??= string.Empty;
        var whole = TypingTime(text);
        if (whole <= TimeSpan.Zero)
        {
            write(text);
            return;
        }

        var characters = System.Globalization.StringInfo.GetTextElementEnumerator(text);
        var count = new System.Globalization.StringInfo(text).LengthInTextElements;
        var each = TimeSpan.FromTicks(whole.Ticks / (count - 1));
        var soFar = new System.Text.StringBuilder(text.Length);
        for (var index = 0; characters.MoveNext(); index++)
        {
            if (index > 0)
            {
                Thread.Sleep(each);
            }

            soFar.Append(characters.GetTextElement());
            write(soFar.ToString());
        }
    }

    /// <summary>Paces every action at <paramref name="pause"/> or more until the returned scope is disposed.</summary>
    /// <param name="pause">The least time an action takes; zero or less paces nothing.</param>
    public static IDisposable Begin(TimeSpan pause) => Begin(pause, TimeSpan.Zero);

    /// <summary>Starts a scene's pacing: the least time an action takes, and the time a typed character takes.</summary>
    /// <param name="pause">The least time an action takes.</param>
    /// <param name="typing">The time a typed character takes; zero to set text at once.</param>
    public static IDisposable Begin(TimeSpan pause, TimeSpan typing) => Begin(pause, typing, TimeSpan.Zero);

    /// <summary>Starts pacing with a pause, a typing rate and a lead; dispose to end it.</summary>
    /// <param name="pause">The least time an action takes.</param>
    /// <param name="typing">The time a typed character takes; zero to set a text at once.</param>
    /// <param name="lead">The time an action waits before it runs when its control had to be scrolled to; zero for none.</param>
    public static IDisposable Begin(TimeSpan pause, TimeSpan typing, TimeSpan lead)
    {
        var scope = new Scope(Math.Max(0, pause.Ticks), Math.Max(0, typing.Ticks), Math.Max(0, lead.Ticks));
        lock (Gate)
        {
            Active.Add(scope);
            Update();
        }

        return scope;
    }

    /// <summary>An action begins: its start, or 0 when it is not paced (nothing records, or another action runs it).</summary>
    internal static long Start()
    {
        _depth++;
        return _depth == 1 && Volatile.Read(ref _pauseTicks) > 0 ? Stopwatch.GetTimestamp() : 0;
    }

    /// <summary>An action ended; when it succeeded and is paced, waits out the rest of the pause.</summary>
    /// <param name="started">What <see cref="Start"/> gave.</param>
    /// <param name="succeeded">Whether the action ran; a failed one is not waited for.</param>
    internal static void End(long started, bool succeeded)
    {
        _depth--;
        if (started == 0 || !succeeded)
        {
            return;
        }

        var left = TimeSpan.FromTicks(Volatile.Read(ref _pauseTicks)) - Stopwatch.GetElapsedTime(started);
        if (left > TimeSpan.Zero)
        {
            Thread.Sleep(left);
        }
    }

    // Under the gate.
    private static void Update()
    {
        Volatile.Write(ref _pauseTicks, Active.Count == 0 ? 0 : Active.Max(scope => scope.Ticks));
        Volatile.Write(ref _typingTicks, Active.Count == 0 ? 0 : Active.Max(scope => scope.TypingTicks));
        Volatile.Write(ref _leadTicks, Active.Count == 0 ? 0 : Active.Max(scope => scope.LeadTicks));
    }

    private sealed class Scope(long ticks, long typingTicks, long leadTicks) : IDisposable
    {
        public long LeadTicks { get; } = leadTicks;

        public long Ticks { get; } = ticks;

        public long TypingTicks { get; } = typingTicks;

        public void Dispose()
        {
            lock (Gate)
            {
                if (Active.Remove(this))
                {
                    Update();
                }
            }
        }
    }
}
