using FlaUI.Core.WindowsAPI;

namespace Bruinet.FlaUI;

/// <summary>
/// One press of a keyboard shortcut: the keys held (<c>Ctrl</c>, <c>Shift</c>, <c>Alt</c>, <c>Win</c>) and
/// the key pressed with them. A shortcut is one of these, or several in a row
/// (<c>Ctrl+K, Ctrl+C</c>).
/// </summary>
/// <param name="Modifiers">The keys held, in the order written.</param>
/// <param name="Key">The key pressed.</param>
/// <param name="Label">The press as it is shown and logged: <c>Ctrl+Shift+N</c>.</param>
public sealed record KeyChord(IReadOnlyList<VirtualKeyShort> Modifiers, VirtualKeyShort Key, string Label)
{
    private static readonly Dictionary<string, (VirtualKeyShort Key, string Name)> Held = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Ctrl"] = (VirtualKeyShort.CONTROL, "Ctrl"),
        ["Control"] = (VirtualKeyShort.CONTROL, "Ctrl"),
        ["Shift"] = (VirtualKeyShort.SHIFT, "Shift"),
        ["Alt"] = (VirtualKeyShort.ALT, "Alt"),
        ["Win"] = (VirtualKeyShort.LWIN, "Win"),
        ["Windows"] = (VirtualKeyShort.LWIN, "Win"),
    };

    private static readonly Dictionary<string, (VirtualKeyShort Key, string Name)> Named = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Enter"] = (VirtualKeyShort.RETURN, "Enter"),
        ["Return"] = (VirtualKeyShort.RETURN, "Enter"),
        ["Esc"] = (VirtualKeyShort.ESCAPE, "Esc"),
        ["Escape"] = (VirtualKeyShort.ESCAPE, "Esc"),
        ["Tab"] = (VirtualKeyShort.TAB, "Tab"),
        ["Space"] = (VirtualKeyShort.SPACE, "Space"),
        ["Backspace"] = (VirtualKeyShort.BACK, "Backspace"),
        ["Delete"] = (VirtualKeyShort.DELETE, "Delete"),
        ["Del"] = (VirtualKeyShort.DELETE, "Delete"),
        ["Insert"] = (VirtualKeyShort.INSERT, "Insert"),
        ["Home"] = (VirtualKeyShort.HOME, "Home"),
        ["End"] = (VirtualKeyShort.END, "End"),
        ["PageUp"] = (VirtualKeyShort.PRIOR, "PageUp"),
        ["PageDown"] = (VirtualKeyShort.NEXT, "PageDown"),
        ["Up"] = (VirtualKeyShort.UP, "Up"),
        ["Down"] = (VirtualKeyShort.DOWN, "Down"),
        ["Left"] = (VirtualKeyShort.LEFT, "Left"),
        ["Right"] = (VirtualKeyShort.RIGHT, "Right"),
    };

    /// <summary>
    /// Reads a shortcut as a person writes it: keys joined by <c>+</c>, presses in a row by <c>,</c>.
    /// The last key of a press is the one pressed: a letter, a digit, <c>F1</c> to <c>F24</c>, or a
    /// name (<c>Enter</c>, <c>Esc</c>, <c>Tab</c>, <c>Space</c>, <c>Delete</c>, <c>Home</c>, <c>Up</c>, ...).
    /// </summary>
    /// <param name="keys">The shortcut: <c>Ctrl+Shift+N</c>, <c>F5</c>, <c>Ctrl+K, Ctrl+C</c>.</param>
    /// <exception cref="ArgumentException">A part names no key, or a press has no key after what is held.</exception>
    public static IReadOnlyList<KeyChord> Parse(string keys)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(keys);
        var chords = new List<KeyChord>();
        foreach (var press in keys.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = press.Split('+', StringSplitOptions.TrimEntries);
            var held = new List<VirtualKeyShort>();
            var names = new List<string>();
            foreach (var part in parts[..^1])
            {
                if (!Held.TryGetValue(part, out var modifier))
                {
                    throw new ArgumentException($"'{part}' in the shortcut '{keys}' is not a key to hold: Ctrl, Shift, Alt or Win.", nameof(keys));
                }

                held.Add(modifier.Key);
                names.Add(modifier.Name);
            }

            var (key, name) = Pressed(parts[^1], keys);
            names.Add(name);
            chords.Add(new KeyChord(held, key, string.Join('+', names)));
        }

        return chords.Count > 0 ? chords : throw new ArgumentException($"'{keys}' names no key.", nameof(keys));
    }

    /// <summary>A shortcut's presses as one label: <c>Ctrl+K, Ctrl+C</c>.</summary>
    /// <param name="chords">The presses.</param>
    public static string LabelOf(IEnumerable<KeyChord> chords)
    {
        ArgumentNullException.ThrowIfNull(chords);
        return string.Join(", ", chords.Select(chord => chord.Label));
    }

    private static (VirtualKeyShort Key, string Name) Pressed(string part, string keys)
    {
        if (Named.TryGetValue(part, out var named))
        {
            return named;
        }

        if (part.Length == 1 && char.IsAsciiLetterOrDigit(part[0]))
        {
            // The letter and digit keys' codes are their upper-case characters.
            var character = char.ToUpperInvariant(part[0]);
            return ((VirtualKeyShort)character, character.ToString());
        }

        if (part.Length is 2 or 3 && part[0] is 'F' or 'f' && int.TryParse(part[1..], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var number) && number is >= 1 and <= 24)
        {
            return ((VirtualKeyShort)((int)VirtualKeyShort.F1 + number - 1), $"F{number}");
        }

        throw new ArgumentException($"'{part}' in the shortcut '{keys}' names no key: a letter, a digit, F1 to F24, or one of {string.Join(", ", Named.Values.Select(key => key.Name).Distinct())}.", nameof(keys));
    }
}
