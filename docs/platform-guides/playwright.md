# Playwright Platform Guide

Use Playwright when web tests need reliable auto-waiting, browser tracing, and
modern browser automation.

## Projects

- `src/Bruinet.Html`
- `src/Bruinet.Html.Playwright`
- `src/Bruinet.Blazor`
- `tests/Bruinet.Blazor.Tests`
- `tests/Bruinet.Html.UITests` (the UI tests and the UAT suite)
- `tests/Bruinet.Blazor.UITests` (the UI tests and the UAT suite)
- `samples/Todo/tests/Bruinet.Samples.Todo.Web.UITests`, `samples/Todo/tests/Bruinet.Samples.Todo.Web.Uat`

## Rules

- Keep browser and page lifecycle in fixtures.
- Keep selectors inside page objects and controls.
- Wait through Bruinet members (`WaitX`, `AssertX`), never with fixed delays. A member is one
  synchronous call with one budget, as on MAUI; there is no async API.
- Html controls have MAUI's members and names (`AssertTextContains`, `SetText`, `Enter`,
  `SelectByText`, `AssertSelectedText`), so a test or a UAT scenario reads the same on both.
- Save traces under the shared artifact layout when enabled.

## A site with a sign-in

`HtmlTestContextOptions` holds what a suite needs from the browser context, so a suite writes no Playwright set-up
of its own:

| Option | What it does |
| --- | --- |
| `StorageStatePath` | Starts the context from a saved sign-in; ignored when the file does not exist yet |
| `Locale`, `ViewportWidth`, `ViewportHeight` | The browser's language and the page's size |
| `NavigationTimeoutMs` | How long opening an address, a reload or going back may take; the browser's own limit is 30 seconds. For an app with a page that loads longer |
| `AllowedHosts` | The hosts the page may navigate to; a navigation elsewhere is refused and listed in `RefusedNavigations`. Keeps a suite off production |

Sign in once per account, then save the context's state with `SaveStorageState(path)` (git-ignored) for the next run.
The account comes from `TestAccounts` and the password is typed with `SetSecret`
([Test accounts](../guides/test-accounts.md)).

`PlaywrightTestContext.CreateAsync` never resumes on Playwright's own thread, so a synchronous fixture may wait on
it (`.GetAwaiter().GetResult()`). A fixture's own `await` on a Playwright call may resume there, and a Bruinet call
after it then blocks the thread Playwright needs: the test hangs. Keep Playwright calls in Bruinet, or behind
`ConfigureAwait(false)`.

## Tabs

A tab's content is a page object of its own (AD-039): derive it from `TabPageBase<TParent, TSelf>`, with the tab's
locator and the panel's, and declare one per tab on the page. `Open()` selects the tab and returns once it is
selected and its panel shown:

```csharp
public sealed class ExpiredTab(InvoicesPage page)
    : TabPageBase<InvoicesPage, ExpiredTab>(page, Locator.ByCss("[role='tab'][data-tab='expired']"), Locator.ByCss("[role='tabpanel']"));

page.Expired.Open();
```

A UI kit's tab page sets its own locators once (Vuetify's `.v-tab` and active `.v-window-item`), in a library of its own.

## JavaScript dialogs

A page's `alert`, `confirm` or `prompt` is the browser's own window, not part of the page. A dialog nobody said how
to answer is dismissed, as a person pressing Cancel. A page object says how the next one is answered, before the
action that opens it, and can assert what it asked:

```csharp
public PostsPage DeleteAndConfirm()
{
    AnswerNextDialog(accept: true);
    DeleteButton.Click();
    return new PostsPage(Context);
}

page.AssertDialogAsked("Are you sure?");
```

An answer holds for one dialog. `AnswerNextDialog(true, "text")` types into a `prompt` first. Only a browser has
these dialogs: on another head the call says so, and its test is a `[BrowserFact]` or `@browser`.

## An app that is not .NET

`WebAppHost.Start` takes a built .NET app, or any command that serves HTTP: a Python, Node or Rust app.
`{port}` and `{url}` in an argument or an environment value become the free port the host picked and the address
on it:

```csharp
using var app = WebAppHost.Start(new WebCommandOptions
{
    FileName = "python",
    Arguments = ["run.py", "start", "--port", "{port}"],
    WorkingDirectory = appFolder,
    StopTimeout = TimeSpan.FromSeconds(10),
});
```

The host waits until `ReadyPath` answers, and stops the app when disposed. With a `StopTimeout` it first closes the
app's input and gives it that long to stop by itself, for an app that writes something as it stops (coverage data);
without one the app is killed.

An app that sends mail gets a mail server of the run's own: [the mail recorder](../guides/mail-recorder.md).

## Run

See [Playwright Run Guide](../run/Playwright.md).
