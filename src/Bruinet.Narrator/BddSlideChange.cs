using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Text;

namespace Bruinet.Narrator;

/// <summary>A line of a <c>Change</c> slide: kept, removed or added, with its number in the file before or after.</summary>
/// <param name="Kind"><c>' '</c> kept, <c>'-'</c> removed, <c>'+'</c> added.</param>
/// <param name="Number">The line's number: in the file after the change, or before it for a removed line.</param>
/// <param name="Text">The line.</param>
internal sealed record BddChangeLine(char Kind, int Number, string Text);

/// <summary>
/// A <c>Change</c> slide's lines: the file (<c>Source</c>) as it is, against what it was (<c>Before</c>: a git revision such as
/// <c>HEAD~1</c> or a commit, or another file). Only the changed lines and three around them are shown; with
/// <c>Motion | on</c> the removed lines go out and the added ones come in.
/// </summary>
internal static class BddSlideChange
{
    private const int Around = 3;

    // The changed lines of the slide's file, or what went wrong reading it.
    public static BddSlideContent Read(BddVideoSlide slide, string baseFolder)
    {
        if (slide.Source is null || BddSlideData.Resolve(slide.Source, baseFolder) is not { } path)
        {
            return new() { Problem = $"No file '{slide.Source}' for the slide '{slide.Title}'." };
        }

        if (Before(slide.Before, path, baseFolder) is not { } before)
        {
            return new() { Problem = $"What '{slide.Source}' was at '{slide.Before}' could not be read for the slide '{slide.Title}': Before is a git revision of the file's repository, or another file." };
        }

        var changes = Shown(Within(Diff(before, File.ReadAllLines(path)), slide.LineRange), out var leftOut);
        return changes.Count == 0
            ? new() { Problem = $"'{slide.Source}' is the same as at '{slide.Before}': the slide '{slide.Title}' has no change to show." }
            : new() { Changes = changes, LeftOut = leftOut ? $"The slide '{slide.Title}' has more changed lines than {BddVideoSlide.MaxFileLines}; it shows the first." : null };
    }

    // The lines before: another file when there is one by that name, else the file at that git revision.
    private static string[]? Before(string? before, string path, string baseFolder)
    {
        if (string.IsNullOrWhiteSpace(before))
        {
            return null;
        }

        if (BddSlideData.Resolve(before, baseFolder) is { } other && File.Exists(other))
        {
            return File.ReadAllLines(other);
        }

        var start = new ProcessStartInfo("git") { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, StandardOutputEncoding = Encoding.UTF8 };
        foreach (var argument in (string[])["-C", Path.GetDirectoryName(path)!, "show", $"{before}:./{Path.GetFileName(path)}"])
        {
            start.ArgumentList.Add(argument);
        }

        try
        {
            using var git = Process.Start(start);
            if (git is null)
            {
                return null;
            }

            var text = git.StandardOutput.ReadToEnd();
            git.WaitForExit();
            return git.ExitCode == 0 ? text.Replace("\r\n", "\n", StringComparison.Ordinal).TrimEnd('\n').Split('\n') : null;
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return null;
        }
    }

    /// <summary>The lines of two versions, kept, removed and added, in order: the longest run of lines both have is kept.</summary>
    public static List<BddChangeLine> Diff(IReadOnlyList<string> before, IReadOnlyList<string> after)
    {
        var (n, m) = (before.Count, after.Count);
        var common = new int[n + 1, m + 1];
        for (var i = n - 1; i >= 0; i--)
        {
            for (var j = m - 1; j >= 0; j--)
            {
                common[i, j] = before[i] == after[j] ? common[i + 1, j + 1] + 1 : Math.Max(common[i + 1, j], common[i, j + 1]);
            }
        }

        var lines = new List<BddChangeLine>();
        var (x, y) = (0, 0);
        while (x < n || y < m)
        {
            if (x < n && y < m && before[x] == after[y])
            {
                lines.Add(new BddChangeLine(' ', y + 1, after[y]));
                (x, y) = (x + 1, y + 1);
            }
            else if (y < m && (x == n || common[x, y + 1] >= common[x + 1, y]))
            {
                lines.Add(new BddChangeLine('+', y + 1, after[y]));
                y++;
            }
            else
            {
                lines.Add(new BddChangeLine('-', x + 1, before[x]));
                x++;
            }
        }

        return lines;
    }

    // With Lines, only the part of the file in that range as it is now, and what was removed inside it.
    internal static List<BddChangeLine> Within(List<BddChangeLine> lines, (int From, int To)? range)
    {
        if (range is not { } shown)
        {
            return lines;
        }

        var (from, to) = shown;

        var first = lines.FindIndex(line => line.Kind != '-' && line.Number >= from);
        var last = lines.FindLastIndex(line => line.Kind != '-' && line.Number <= to);
        if (first < 0 || last < first)
        {
            return [];
        }

        // The diff puts a removed line after what replaced it: one right after the range's last line was in it.
        while (last + 1 < lines.Count && lines[last + 1].Kind == '-')
        {
            last++;
        }

        return lines.GetRange(first, last - first + 1);
    }

    // From three lines before the first change to three after the last, at most as many as a File slide shows.
    private static List<BddChangeLine> Shown(List<BddChangeLine> lines, out bool leftOut)
    {
        var first = lines.FindIndex(line => line.Kind != ' ');
        if (first < 0)
        {
            leftOut = false;
            return [];
        }

        var last = lines.FindLastIndex(line => line.Kind != ' ');
        var from = Math.Max(0, first - Around);
        var to = Math.Min(lines.Count - 1, last + Around);
        leftOut = to - from + 1 > BddVideoSlide.MaxFileLines;
        return lines.GetRange(from, Math.Min(to - from + 1, BddVideoSlide.MaxFileLines));
    }

    // The lines as the page shows them: a sign, the number and the coloured code; with Motion, what goes and comes is timed.
    public static string Html(IReadOnlyList<BddChangeLine> lines, string? source, bool motion)
    {
        var kind = BddSlideSyntax.Kind(source);
        var html = new StringBuilder();
        var (removed, added) = (0, 0);
        foreach (var line in lines)
        {
            var (name, delay) = line.Kind switch
            {
                '-' => (" del", 0.8 + (0.15 * removed++)),
                '+' => (" add", 1.8 + (0.2 * added++)),
                _ => (string.Empty, 0d),
            };
            var style = motion && line.Kind != ' ' ? string.Create(CultureInfo.InvariantCulture, $" style=\"animation-delay:{delay:0.##}s\"") : string.Empty;
            html.Append(CultureInfo.InvariantCulture, $"<div class=\"line{name}\"{style}><span class=\"no\">{line.Number}</span><span class=\"sign\">{(line.Kind == ' ' ? "&nbsp;" : WebUtility.HtmlEncode(line.Kind.ToString()))}</span>{BddSlideSyntax.Colour(BddSlideContent.Cut(line.Text), kind)}</div>");
        }

        return html.ToString();
    }
}
