namespace Bruinet.Narrator;

/// <summary>
/// The cards a script's fields make: an opening card of its title (<c>Card | on</c>, with <c>Series</c> and
/// <c>Number</c> under it) and an end card of what to watch next (<c>Next</c>). Both are <c>Title</c> slides with
/// nothing said over them.
/// </summary>
public static class BddVideoCards
{
    /// <summary>How long the opening card shows.</summary>
    public const double OpeningSeconds = 3;

    /// <summary>How long the end card shows.</summary>
    public const double EndSeconds = 4;

    /// <summary>A card: a Title slide's scene.</summary>
    /// <param name="title">Its title.</param>
    /// <param name="subtitle">The line under it; null for none.</param>
    /// <param name="seconds">How long it shows.</param>
    /// <param name="line">The field's line in the script.</param>
    public static BddVideoScene Card(string title, string? subtitle, double seconds, int line)
        => new(title, null, null, null, [], line, line) { Slide = new BddVideoSlide(title, BddSlideLayout.Title) { Subtitle = subtitle, Hold = TimeSpan.FromSeconds(seconds), ImageLine = line } };

    // The fields as the parser reads them, and the cards they add once the script is read.
    internal sealed class Fields
    {
        private bool _opening;
        private int _openingLine = 1;
        private string? _series;
        private string? _number;
        private string? _next;
        private int _nextLine = 1;

        // Whether the row is one of the cards' fields.
        public bool Read(IReadOnlyList<string> cells, int number, Action<BddDiagnosticSeverity, string, string, int> report)
        {
            switch (cells[0].ToLowerInvariant())
            {
                case "card" when cells[1].Equals("on", StringComparison.OrdinalIgnoreCase) || cells[1].Equals("off", StringComparison.OrdinalIgnoreCase):
                    _opening = cells[1].Equals("on", StringComparison.OrdinalIgnoreCase);
                    _openingLine = number;
                    return true;
                case "card":
                    report(BddDiagnosticSeverity.Error, BddVideoScriptParser.BadValueCode, $"Card is on (the video opens on a card of its title, Series and Number) or off: not '{cells[1]}'.", number);
                    return true;
                case "series":
                    _series = cells[1].Length > 0 ? cells[1] : null;
                    return true;
                case "number":
                    _number = cells[1].Length > 0 ? cells[1] : null;
                    return true;
                case "next":
                    _next = cells[1].Length > 0 ? cells[1] : null;
                    _nextLine = number;
                    return true;
                default:
                    return false;
            }
        }

        // The opening card is the video's first part: what the script numbers after it moves up by one.
        public void Add(string title, List<BddVideoScene> scenes, ref List<BddSceneLabel> labels, ref List<BddAvatarScene> stands, ref List<BddSceneNote> notes)
        {
            if (_opening)
            {
                var subtitle = string.Join(" · ", new[] { _series, _number }.Where(part => !string.IsNullOrEmpty(part)));
                scenes.Insert(0, Card(title, subtitle.Length > 0 ? subtitle : null, OpeningSeconds, _openingLine));
                labels = [.. labels.Select(label => label with { Number = label.Number + 1 })];
                stands = [.. stands.Select(stand => stand with { Number = stand.Number + 1 })];
                notes = [.. notes.Select(note => note with { Number = note.Number + 1 })];
            }

            if (_next is not null)
            {
                scenes.Add(Card("Next", _next, EndSeconds, _nextLine));
            }
        }
    }
}
