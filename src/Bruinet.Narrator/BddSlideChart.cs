using System.Globalization;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace Bruinet.Narrator;

/// <summary>What a <c>Chart</c> slide draws (<c>Kind</c>).</summary>
public enum BddChartKind
{
    /// <summary>A bar for each row, its value at its end.</summary>
    Bar,

    /// <summary>A line through the rows' values, a dot and the value at each.</summary>
    Line,
}

/// <summary>
/// A <c>Chart</c> slide's picture: one series of up to <see cref="MaxPoints"/> values, from the slide's
/// <c>Label | Value</c> table or its Data file, drawn as SVG with no chart library. With <c>Motion | on</c> the bars
/// grow, or the line is drawn, from left to right.
/// </summary>
public static partial class BddSlideChart
{
    /// <summary>The most values a chart shows.</summary>
    public const int MaxPoints = 12;

    private const double Width = 1600;
    private const double Height = 620;

    /// <summary>A value as a number: <c>1,234</c>, <c>€ 3.20</c> and <c>45%</c> read as 1234, 3.2 and 45; null when it holds none.</summary>
    /// <param name="value">The value as written.</param>
    public static double? Number(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        var match = NumberPattern().Match(value.Replace(",", string.Empty, StringComparison.Ordinal));
        return match.Success && double.TryParse(match.Value, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var number) ? number : null;
    }

    /// <summary>The chart as SVG.</summary>
    /// <param name="points">The labels and values, in order; only the first <see cref="MaxPoints"/> are drawn.</param>
    /// <param name="kind">Bars or a line.</param>
    /// <param name="motion">Whether it builds up when the slide shows.</param>
    public static string Svg(IReadOnlyList<BddSlideNumber> points, BddChartKind kind, bool motion)
    {
        ArgumentNullException.ThrowIfNull(points);
        var shown = points.Take(MaxPoints).Select(point => (point.Label, point.Value, Number: Number(point.Value) ?? 0)).ToList();
        var svg = new StringBuilder();
        svg.Append(CultureInfo.InvariantCulture, $"<svg class=\"chart chart-{kind.ToString().ToLowerInvariant()}{(motion ? " moving" : string.Empty)}\" viewBox=\"0 0 {F(Width)} {F(Height)}\" xmlns=\"http://www.w3.org/2000/svg\">");
        if (shown.Count > 0)
        {
            var top = Math.Max(shown.Max(point => point.Number), 0);
            var bottom = Math.Min(shown.Min(point => point.Number), 0);
            var span = top - bottom is > 0 and var range ? range : 1;
            if (kind == BddChartKind.Bar)
            {
                Bars(svg, shown, bottom, span);
            }
            else
            {
                Line(svg, shown, bottom, span);
            }
        }

        return svg.Append("</svg>").ToString();
    }

    // A bar for each row, one under the other: the label on the left, the value at the bar's end.
    private static void Bars(StringBuilder svg, List<(string Label, string Value, double Number)> shown, double bottom, double span)
    {
        const double labels = 420;
        var row = Height / shown.Count;
        var bar = Math.Min(row * 0.66, 64);
        var room = Width - labels - 180;
        var zero = labels + (room * (0 - bottom) / span);
        for (var index = 0; index < shown.Count; index++)
        {
            var (label, value, number) = shown[index];
            var y = (row * index) + ((row - bar) / 2);
            var length = room * Math.Abs(number) / span;
            var x = number < 0 ? zero - length : zero;
            var delay = F(index * 0.12);
            svg.Append(CultureInfo.InvariantCulture, $"<text class=\"chart-label\" x=\"{F(labels - 24)}\" y=\"{F(y + (bar / 2))}\" text-anchor=\"end\" dominant-baseline=\"middle\">{Encode(label)}</text>");
            svg.Append(CultureInfo.InvariantCulture, $"<rect class=\"chart-bar\" style=\"animation-delay:{delay}s\" x=\"{F(x)}\" y=\"{F(y)}\" width=\"{F(Math.Max(length, 2))}\" height=\"{F(bar)}\" rx=\"6\"/>");
            svg.Append(CultureInfo.InvariantCulture, $"<text class=\"chart-value\" style=\"animation-delay:{delay}s\" x=\"{F(x + Math.Max(length, 2) + 18)}\" y=\"{F(y + (bar / 2))}\" dominant-baseline=\"middle\">{Encode(value)}</text>");
        }
    }

    // A line through the values from left to right, a dot and the value at each, the labels along the bottom.
    private static void Line(StringBuilder svg, List<(string Label, string Value, double Number)> shown, double bottom, double span)
    {
        const double margin = 80;
        const double axis = 80;
        var step = shown.Count > 1 ? (Width - (2 * margin)) / (shown.Count - 1) : 0;
        var points = shown.Select((point, index) => (X: margin + (step * index) + (shown.Count > 1 ? 0 : (Width / 2) - margin), Y: (Height - axis) - ((Height - axis - 70) * (point.Number - bottom) / span))).ToList();
        svg.Append(CultureInfo.InvariantCulture, $"<polyline class=\"chart-line\" pathLength=\"1\" points=\"{string.Join(' ', points.Select(point => $"{F(point.X)},{F(point.Y)}"))}\"/>");
        for (var index = 0; index < shown.Count; index++)
        {
            var delay = F(index * 0.12);
            svg.Append(CultureInfo.InvariantCulture, $"<circle class=\"chart-dot\" style=\"animation-delay:{delay}s\" cx=\"{F(points[index].X)}\" cy=\"{F(points[index].Y)}\" r=\"10\"/>");
            svg.Append(CultureInfo.InvariantCulture, $"<text class=\"chart-value\" style=\"animation-delay:{delay}s\" x=\"{F(points[index].X)}\" y=\"{F(points[index].Y - 28)}\" text-anchor=\"middle\">{Encode(shown[index].Value)}</text>");
            svg.Append(CultureInfo.InvariantCulture, $"<text class=\"chart-label\" x=\"{F(points[index].X)}\" y=\"{F(Height - 20)}\" text-anchor=\"middle\">{Encode(shown[index].Label)}</text>");
        }
    }

    private static string Encode(string text) => WebUtility.HtmlEncode(text);

    private static string F(double value) => Math.Round(value, 1).ToString("0.#", CultureInfo.InvariantCulture);

    [GeneratedRegex(@"-?\d+(\.\d+)?")]
    private static partial Regex NumberPattern();
}
