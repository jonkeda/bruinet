using System.Text.RegularExpressions;
using Bruinet.Core.Exceptions;
using Bruinet.Core.Locators;
using Bruinet.Core.Testing;
using Bruinet.Html.Http;
using Bruinet.Html.Interfaces;

namespace Bruinet.Spec.Http;

/// <summary>
/// Asks a running app the cells of a screen (<c>docs/spec/table-formats.md</c>) on the plain HTML head. Every
/// cell is asked on its own: the data is reset when a reset is given, the user of "As" signs in, the form is
/// opened and filled with each field's example, and one thing is changed. The fields and the button are those of
/// one form: the first on the page with the button of "Sent by". A field is a text field: a checkbox, a radio
/// button or a list is not asked rightly yet.
/// </summary>
public sealed partial class TableAsker
{
    private readonly string _site;
    private readonly IReadOnlyList<ScreenTable> _screens;
    private readonly IReadOnlyList<string> _messages;
    private readonly IReadOnlyList<TableUser> _users;
    private readonly TestAccounts? _accounts;
    private readonly Action? _reset;

    /// <summary>Makes an asker for one app.</summary>
    /// <param name="site">The app's address, such as <c>http://127.0.0.1:5000</c>.</param>
    /// <param name="screens">The app's screens: the ones to ask, and the ones users sign in on.</param>
    /// <param name="messages">The messages the app is known to show, each as in the messages file.</param>
    /// <param name="users">The users of the rights file, with the screen and the test account each signs in with.</param>
    /// <param name="accounts">The test accounts (<c>TestAccounts.md</c> and its local file) the users name; null when no screen needs a user.</param>
    /// <param name="reset">Puts the app's data back before a cell is asked; null when the app has no way to.</param>
    public TableAsker(string site, IEnumerable<ScreenTable> screens, IEnumerable<string> messages, IEnumerable<TableUser> users, TestAccounts? accounts = null, Action? reset = null)
    {
        ArgumentException.ThrowIfNullOrEmpty(site);
        _site = site;
        _screens = [.. screens];
        // The one with the most words of its own first: "Title is required." before "{field} is required.".
        _messages = [.. messages.OrderByDescending(message => Placeholder().Replace(message, string.Empty).Length)];
        _users = [.. users];
        _accounts = accounts;
        _reset = reset;
    }

    /// <summary>Asks every cell of a screen, in the order of <see cref="ScreenTable.Cells"/>.</summary>
    /// <param name="screen">The screen to ask.</param>
    public IReadOnlyList<TableCellResult> Ask(ScreenTable screen)
    {
        ArgumentNullException.ThrowIfNull(screen);
        List<TableCellResult> results = [];
        foreach (var field in screen.Fields)
        {
            foreach (var column in screen.CellColumns)
                results.Add(Result(screen, ScreenTable.CellName(field.Name, column), field[column], context => AskField(context, screen, field, column)));
        }

        if (screen.HasOrder)
        {
            var refused = screen.Fields.Where(field => TableAnswer.IsMessage(field[ScreenTable.EmptySentAnyway])).ToList();
            results.Add(Result(screen, ScreenTable.Order, refused[0][ScreenTable.EmptySentAnyway], context =>
            {
                foreach (var field in refused)
                    Field(context, screen, field.Name).Fill(string.Empty);
                return Send(context, screen, unchecked_: true);
            }));
        }

        foreach (var refusal in screen.Refusals)
        {
            results.Add(refusal.With.Count == 0
                ? new(screen.Name, refusal.When, refusal.Answer, null, "The refusal has no \"With\": the table check does not know what to fill in.")
                : Result(screen, refusal.When, refusal.Answer, context =>
                {
                    foreach (var (name, value) in refusal.With)
                        Field(context, screen, name).Fill(Written(value));
                    return Send(context, screen, unchecked_: false);
                }));
        }

        return results;
    }

    private TableCellResult Result(ScreenTable screen, string cell, string expected, Func<HttpTestContext, string> ask)
    {
        try
        {
            _reset?.Invoke();
            using var context = new HttpTestContext(new HttpTestContextOptions { BaseUrl = _site });
            SignIn(context, screen.As);
            context.NavigateTo(screen.ReachedBy);
            if (context.LastStatus is >= 400 and var status)
                return new(screen.Name, cell, expected, null, $"{screen.ReachedBy} answered {status} for {screen.As}: the form did not open.", Tried: true);

            // What the form starts with is read before anything is filled in.
            if (cell.EndsWith(" · " + ScreenTable.StartsWith, StringComparison.OrdinalIgnoreCase))
                return new(screen.Name, cell, expected, ask(context));
            foreach (var field in screen.Fields.Where(field => field.Example is not null and not ScreenDraft.Open))
                Field(context, screen, field.Name).Fill(Written(field.Example!));
            return new(screen.Name, cell, expected, ask(context));
        }
        catch (Exception problem) when (problem is InvalidOperationException or BruinetException)
        {
            // The check tried and got no answer. That is not a cell that passed, and not one something else holds.
            return new(screen.Name, cell, expected, null, problem.Message, Tried: true);
        }
    }

    private string AskField(HttpTestContext context, ScreenTable screen, ScreenField field, string column)
    {
        var element = Field(context, screen, field.Name);
        if (Is(column, ScreenTable.StartsWith))
        {
            var value = element.InputValue;
            return value.Length == 0 ? "Empty" : $"\"{value.ReplaceLineEndings("\\n")}\"";
        }

        if (Is(column, ScreenTable.StoppedByTheBrowser))
        {
            element.Fill(string.Empty);
            var before = context.Loads;
            Button(context, screen).Click();
            if (context.Loads != before)
                return "no";

            // The browser checks the whole form. Another field may be what stopped it.
            return element.GetAttribute("required") is not null
                ? "yes"
                : throw new InvalidOperationException($"The form was stopped, and \"{field.Name}\" is not marked required: another field stopped it. Give every field an \"Example\" the app takes.");
        }

        if (Is(column, ScreenTable.LeftOut))
            context.LeaveOutOfNextForm(field.Name);
        else
            element.Fill(string.Empty);
        return Send(context, screen, unchecked_: true);
    }

    // Sends the form and says the app's answer in the words of the format.
    private string Send(HttpTestContext context, ScreenTable screen, bool unchecked_)
    {
        var before = context.Loads;
        if (unchecked_)
            context.SkipNextFormChecks();
        Button(context, screen).Click();
        if (context.Loads == before)
            throw new InvalidOperationException("The browser's own check stopped the form before it was sent. Give every field an \"Example\" the app takes.");
        if (context.LastStatus is >= 400 and var status)
            return status.ToString(System.Globalization.CultureInfo.InvariantCulture);

        var text = context.Driver.PageRoot.Text ?? string.Empty;
        if (_messages.FirstOrDefault(message => TableAnswer.Find(message, text) is not null) is { } shown)
            return $"\"{shown}\"";
        return Shows(context, screen) ? TableAnswer.ShownAgain : TableAnswer.Accepted;
    }

    private void SignIn(HttpTestContext context, string who)
    {
        if (who.Length == 0 || Is(who, TableCheck.Anyone))
            return;
        var user = _users.FirstOrDefault(user => Is(user.Name, who))
            ?? throw new InvalidOperationException($"The rights file's \"Users\" does not say how \"{who}\" signs in.");
        var screen = _screens.FirstOrDefault(screen => Is(screen.Name, user.SignsInOn))
            ?? throw new InvalidOperationException($"\"{who}\" signs in on \"{user.SignsInOn}\", and there is no such screen.");
        // A missing account is a broken set-up, not a cell that could not be asked: it ends the run (AD-038).
        var account = (_accounts ?? throw new TestAccountException($"\"{who}\" signs in with the account {user.Account}, and no {TestAccounts.FileName} was given."))
            .Get(user.Account);
        var secret = screen.Fields.FirstOrDefault(field => field.Kind.Contains("password", StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidOperationException($"{screen.Name} has no field of the kind password to sign in with.");
        var name = screen.Fields.FirstOrDefault(field => field != secret)
            ?? throw new InvalidOperationException($"{screen.Name} has no field for the account's username.");
        context.NavigateTo(screen.ReachedBy);
        Field(context, screen, name.Name).Fill(account.Username);
        Field(context, screen, secret.Name).Fill(account.Password);
        var before = context.Loads;
        Button(context, screen).Click();
        if (context.Loads == before || context.LastStatus >= 400 || Shows(context, screen))
            throw new InvalidOperationException($"Signing in as \"{who}\" on {screen.Name} with the account {user.Account} did not work: the app did not take it.");
    }

    // Whether the page shows the screen's form: the form of its button, with every field of the screen.
    private static bool Shows(HttpTestContext context, ScreenTable screen) =>
        screen.Fields.Count > 0 && Form(context, screen) is { } form && screen.Fields.All(field => form.TryFindElement(ByName(field.Name)) is not null);

    // The form of the screen: the first on the page with the button of "Sent by". Null when the page has none.
    private static IHtmlElement? Form(HttpTestContext context, ScreenTable screen) =>
        context.FindElements(Locator.ByCss("form")).FirstOrDefault(form => ButtonIn(form, screen) is not null);

    private static IHtmlElement Field(HttpTestContext context, ScreenTable screen, string name) =>
        (Form(context, screen) ?? throw NoButton(context, screen)).TryFindElement(ByName(name))
        ?? throw new InvalidOperationException($"The form of {screen.Name} ({context.CurrentUrl}) has no field with the name \"{name}\".");

    private static IHtmlElement Button(HttpTestContext context, ScreenTable screen) =>
        Form(context, screen) is { } form ? ButtonIn(form, screen)! : throw NoButton(context, screen);

    // The button of "Sent by": a button that sends the form, with that value or that text.
    private static IHtmlElement? ButtonIn(IHtmlElement form, ScreenTable screen) =>
        form.FindElements(Locator.ByCss("input[type=submit], button:not([type=button]):not([type=reset])"))
            .FirstOrDefault(button => Is(button.GetAttribute("value") ?? string.Empty, screen.SentBy) || Is(button.Text ?? string.Empty, screen.SentBy));

    private static InvalidOperationException NoButton(HttpTestContext context, ScreenTable screen) =>
        new($"{screen.Name} ({context.CurrentUrl}) has no form with a button \"{screen.SentBy}\".");

    // A value as it is typed: the format writes a line break as \n.
    private static string Written(string value) => value.Replace("\\n", "\n", StringComparison.Ordinal);

    private static Locator ByName(string name) => Locator.ByCss($"[name=\"{name.Replace("\"", "\\\"", StringComparison.Ordinal)}\"]");

    private static bool Is(string left, string right) => string.Equals(left.Trim(), right.Trim(), StringComparison.OrdinalIgnoreCase);

    [GeneratedRegex(@"\{(\w+|\?)\}")]
    private static partial Regex Placeholder();
}
