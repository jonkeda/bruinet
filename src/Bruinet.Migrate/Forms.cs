using System.Globalization;
using System.Text;
using AngleSharp.Html.Dom;
using AngleSharp.Html.Parser;
using Bruinet.Api.Replay;

namespace Bruinet.Migrate;

// What a browser does with a form: which form of a page a request is sent from, the hidden fields it carries, and a
// body as a browser writes it. The request files use it when they are made, and the exchanges when a request takes
// its hidden fields from the app that is asked.
internal static class Forms
{
    public const string FormType = "application/x-www-form-urlencoded";

    // The form on a page that is sent with a method to a target, and its hidden fields with what the page gave them.
    // Without a target it is the form of the method that has a field of the given names. With a number it is that
    // form of the page, among those of the method and the target, from 1. A choice between forms that would change the
    // request is never made in silence: forms that are level and whose hidden fields differ stop it. `who` and
    // `column` say whose request it is and which word names the form, for the message.
    public static (string Action, IReadOnlyList<(string Name, string Value)> Fields) Pick(HttpExchange answer, string page, int? number, string method, string? target, IReadOnlyList<string> names, string who, string column)
    {
        using var document = new HtmlParser().ParseDocument(Encoding.UTF8.GetString(HttpWholeExchange.ResponseBytes(answer)));
        var forms = document.Forms.Where(form => string.Equals(form.GetAttribute("method") ?? "GET", method, StringComparison.OrdinalIgnoreCase))
            .Select(form => (Form: form, Action: Action(page, form.GetAttribute("action"))))
            .Where(form => target is null || form.Action == target || Path(form.Action) == Path(target))
            .Select(form => (form.Action, Exact: form.Action == target, Named: form.Form.Elements.Any(element => names.Contains(element.GetAttribute("name") ?? string.Empty, StringComparer.Ordinal)), Fields: HiddenOf(form.Form)))
            .ToList();
        var sent = $"sent with {method}{(target is null ? string.Empty : " to " + target)}";
        if (forms.Count == 0)
        {
            throw new NoFormException(who, $"the page {page} (answered {answer.Status.ToString(CultureInfo.InvariantCulture)}) has no form that is {sent}");
        }

        if (number is { } asked)
        {
            return asked <= forms.Count
                ? (forms[asked - 1].Action, forms[asked - 1].Fields)
                : throw new InvalidOperationException($"{who}: the page {page} has {forms.Count.ToString(CultureInfo.InvariantCulture)} forms that are {sent}, and '{column}' asks for form {asked.ToString(CultureInfo.InvariantCulture)}.");
        }

        var ranked = forms.OrderByDescending(form => form.Exact).ThenByDescending(form => form.Named).ToList();
        var level = ranked.Where(form => form.Exact == ranked[0].Exact && form.Named == ranked[0].Named).ToList();
        return level.TrueForAll(form => form.Fields.SequenceEqual(level[0].Fields))
            ? (ranked[0].Action, ranked[0].Fields)
            : throw new InvalidOperationException($"{who}: the page {page} has {level.Count.ToString(CultureInfo.InvariantCulture)} forms that are {sent}, and their hidden fields differ: '{column}' says which, as in '{page} form 2'.");
    }

    // The form's hidden fields without those a post leaves out, each matched by its name as it is written. A name the
    // form does not have stops it: the post would then not be the case its row says.
    public static IReadOnlyList<(string Name, string Value)> Without(IReadOnlyList<(string Name, string Value)> hidden, IReadOnlyList<string>? names, string page, string who)
    {
        if (names is not { Count: > 0 })
        {
            return hidden;
        }

        if (names.FirstOrDefault(name => !hidden.Any(field => field.Name == name)) is { } unknown)
        {
            throw new NoFormException(
                who,
                $"the form on {page} has no hidden field '{unknown}' to leave out (it has {(hidden.Count == 0 ? "none" : string.Join(", ", hidden.Select(field => field.Name).Distinct(StringComparer.Ordinal)))})",
                "'Token' leaves out a field of each app's own form: a name of one app's form alone follows 'old' or 'new', as in 'own, without old __VIEWSTATE; new _handler'.");
        }

        return [.. hidden.Where(field => !names.Contains(field.Name, StringComparer.Ordinal))];
    }

    // The body a browser sends: the form's hidden fields first, but those the body gives itself, then the body.
    public static string WithHidden(IReadOnlyList<(string Name, string Value)> hidden, string body)
    {
        var own = Names(body);
        return string.Join('&', hidden.Where(field => !own.Contains(field.Name, StringComparer.Ordinal)).Select(field => Encoded(field.Name) + "=" + Encoded(field.Value)).Concat(body.Length > 0 ? [body] : []));
    }

    // A body's fields under the names another app gives them. A field the names do not have, and every value, stay
    // as they are written.
    public static string Renamed(string body, IReadOnlyDictionary<string, string> names)
    {
        if (names.Count == 0 || body.Length == 0)
        {
            return body;
        }

        return string.Join('&', body.Split('&').Select(pair =>
        {
            var equals = pair.IndexOf('=', StringComparison.Ordinal);
            var name = Decoded(equals < 0 ? pair : pair[..equals]);
            return names.TryGetValue(name, out var other) ? Encoded(other) + (equals < 0 ? string.Empty : pair[equals..]) : pair;
        }));
    }

    // Where a form is sent: its action, read from the page it is on.
    public static string Action(string page, string? action)
        => string.IsNullOrEmpty(action) ? page : new Uri(new Uri("http://localhost" + page), action).PathAndQuery;

    public static string Path(string target) => target.Split('?')[0];

    // The names of the fields of a body as it is written.
    public static List<string> Names(string body)
        => [.. body.Split('&', StringSplitOptions.RemoveEmptyEntries).Select(pair => Decoded(pair.Split('=')[0]))];

    // A form's value as a browser writes it.
    public static string Encoded(string text)
    {
        var encoded = new StringBuilder();
        foreach (var value in Encoding.UTF8.GetBytes(text))
        {
            var character = (char)value;
            if (char.IsAsciiLetterOrDigit(character) || character is '*' or '-' or '.' or '_')
            {
                encoded.Append(character);
            }
            else if (character == ' ')
            {
                encoded.Append('+');
            }
            else
            {
                encoded.Append(CultureInfo.InvariantCulture, $"%{value:X2}");
            }
        }

        return encoded.ToString();
    }

    private static string Decoded(string written) => Uri.UnescapeDataString(written.Replace('+', ' '));

    private static List<(string Name, string Value)> HiddenOf(IHtmlFormElement form)
        => [.. form.Elements.OfType<IHtmlInputElement>()
            .Where(input => string.Equals(input.GetAttribute("type"), "hidden", StringComparison.OrdinalIgnoreCase) && input.GetAttribute("name") is { Length: > 0 })
            .Select(input => (input.GetAttribute("name")!, input.GetAttribute("value") ?? string.Empty))];
}

// The cookies a browser would hold: what it sent, changed by what an answer set.
internal sealed class CookieJar
{
    private readonly List<(string Name, string Value)> _cookies;

    public CookieJar(string header)
        => _cookies = [.. header.Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).Select(cookie => cookie.Split('=', 2)).Select(pair => (pair[0], pair.Length > 1 ? pair[1] : string.Empty))];

    public string Header => string.Join("; ", _cookies.Select(cookie => cookie.Name + "=" + cookie.Value));

    // `second`: what the app's clock says, for a cookie that ends at a date.
    public void Take(HttpExchange answer, long? second)
    {
        foreach (var set in (answer.ResponseHeaderList ?? []).Where(header => string.Equals(header[0], "Set-Cookie", StringComparison.OrdinalIgnoreCase)).Select(header => header[1]))
        {
            var parts = set.Split(';', StringSplitOptions.TrimEntries);
            var pair = parts[0].Split('=', 2);
            var name = pair[0];
            string? Attribute(string wanted) => parts.Skip(1).Select(part => part.Split('=', 2)).Where(part => string.Equals(part[0], wanted, StringComparison.OrdinalIgnoreCase)).Select(part => part.Length > 1 ? part[1] : string.Empty).FirstOrDefault();
            var now = second is { } fixedAt ? DateTimeOffset.FromUnixTimeSeconds(fixedAt) : DateTimeOffset.UtcNow;
            var ended = (Attribute("Max-Age") is { } age && long.TryParse(age, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var seconds) && seconds <= 0)
                || (Attribute("Max-Age") is null && Attribute("Expires") is { } expires && DateTimeOffset.TryParse(expires, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var until) && until <= now);
            var at = _cookies.FindIndex(cookie => cookie.Name == name);
            if (ended)
            {
                _cookies.RemoveAll(cookie => cookie.Name == name);
            }
            else if (at >= 0)
            {
                _cookies[at] = (name, pair.Length > 1 ? pair[1] : string.Empty);
            }
            else
            {
                _cookies.Add((name, pair.Length > 1 ? pair[1] : string.Empty));
            }
        }
    }
}

// A page that has no form a request is sent from, or whose form has no hidden field the request leaves out. Recording it stops; on the new app it is an answer that differs: the
// page may not be built yet, and the other exchanges are still asked.
internal sealed class NoFormException(string who, string what, string hint = "'Form on' names the page a form is on when it is not the address it is sent to; a request that carries no hidden field has 'none' under 'Token'.")
    : InvalidOperationException($"{who}: {what}. {hint}")
{
    // What is missing, without whose request it was and the hint.
    public string What { get; } = what;
}
