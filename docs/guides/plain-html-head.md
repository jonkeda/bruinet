# The Plain HTML Head

A suite for a server-rendered site can run its page objects, controls and feature files without a
browser: Bruinet fetches the pages over HTTP and reads the HTML, through the same `IHtmlTestContext`.
A run picks its head with `BRUINET_HEAD=http`; the browser stays the judge at every gate. The decision
is [AD-050](../../.docs/decisions/ad-050-a-server-rendered-site-runs-over-http-without-a-browser.md).

## When To Use It

For an app whose pages come from the server as HTML: Flask, Django, Rails, Razor Pages, axum with
templates. Not for a page that script builds: there is nothing to read. A Blazor suite uses
[the bUnit head](bunit.md).

During development, to run every scenario in seconds, and to reach what a browser cannot: the server's
own answer to a form the browser would stop. At a gate, run the browser head.

## Running It

```bash
BRUINET_HEAD=http dotnet test
```

Unset is the browser. A value that names no head stops the run with a message.

## Giving A Suite This Head

1. Reference `Bruinet.Html.Http`.
2. Make the context where the suite makes its browser context:

```csharp
_context = WebHeads.IsHttp
    ? new HttpTestContext(options)
    : await PlaywrightTestContext.CreateAsync(options);
```

A suite on `HtmlTestFixtureBase` overrides `CreateHttpContext(options)` to return
`new HttpTestContext(options)`. The head needs only the options' `BaseUrl`. Page objects and scenarios
need no change.

## The Sample

`samples/Bruinet.Samples.Html.App` is a server-rendered site in plain HTML that Bruinet tests this head on: a notes
app with a sign-in, a page per control contract under `/contracts`, and a script corner under `/script` where only
script gives the answer. Its suite, `tests/Bruinet.Samples.Html.UITests`, runs on both heads:

```bash
BRUINET_HEAD=http dotnet test tests/Bruinet.Samples.Html.UITests    # the scenarios and code tests over HTTP
dotnet test tests/Bruinet.Samples.Html.UITests                      # the same in a browser
```

The control contracts and the script corner run on both heads in either run. A test without a tag that passes on
one head and fails on the other is a bug in this head.

Every test has data of its own: the sample keeps one set per value of the header `X-Bruinet-Test`
(`HttpTestContextOptions.DefaultHeaders`), or of the cookie that `/_test/use/{id}` sets for a browser.

## What It Does

| A browser | This head |
| --- | --- |
| Opens an address | A GET; redirects are followed, each one in the step log |
| A click on a link | A GET of its address |
| A click on a submit button | The browser's form checks, then the form is sent with that button's name and value |
| Enter in a form's field | Sends the form |
| Typing, checking, selecting | Changes the page as read, until the form is sent |
| Cookies | Kept per context; `ResetAppState` forgets them |
| Back and forward | The page as it was, without a request |
| An error answer (403, 404) | A page like any other; `AssertStatus(403)` on a page object reads the status, on this head and in a browser |
| A screenshot | The page's HTML, saved as `.html` |

`AllowedHosts` in the options are the hosts a request may go to; without them, the base address's own
host. `HttpTestContextOptions.DefaultHeaders` are sent with every request.

## The Language

The options' `Locale` is the language the pages are asked in: both heads send it as `Accept-Language`. A page
object changes it while the run goes on, for an app that has its pages in several languages:

```csharp
[BddGiven("I read in Spanish")]
public void ReadInSpanish() => new SignInPage(_context).AskIn("es");
```

`AskIn` holds for every request of the context from then on, on this head and in a browser; `AskIn(null)` puts back
what the context started with. A suite that sets a language for a scenario puts it back when the scenario ends. A
page that is open stays as it was asked: open it again. In a browser only the header changes, not what the page's
script reads as the browser's language, and requests are rewritten while a language is set, so nothing is cached
then. The sample's `/language` shows the header the app got, and its `LanguageTests` run on both heads.

Nothing changes between two requests, so the head does not wait: a control that is not there fails in
about 50 ms.

## What Needs A Browser

Mark a test `[BrowserFact("why")]` and a scenario `@browser`: on this head they are skipped with the
reason, so the run still lists them.

| Needs a browser | Why |
| --- | --- |
| Layout and style: `Location`, `Size`, `Rect`, `GetCssValue`, `ClickAt`, `Hover`, `Swipe` | No layout engine |
| Script: `Evaluate`, an element with `onclick`, a form with `onsubmit`, a JavaScript dialog | No JavaScript engine |
| A click on what is no link, button or form control | Only a handler could make it do something |
| Keys other than Enter in a form's field | Nothing listens |
| Frames | Not loaded |
| A download | Not kept: its content is read as a page |
| XPath and accessible-name locators | Not supported; use a test id |

Each ends its call at once with `NeedsBrowserException`, naming what was asked.

## What Only This Head Does

A browser never sends a form with an empty required field, so it never sees what the server answers to
one. A page object says so, and the head sends the next form as it is:

```csharp
[BddWhen("I send the form unchecked")]
public NewPostPage SendUnchecked()
{
    SkipNextFormChecks();
    SaveButton.Click();
    return this;
}
```

Tag the scenario `@http`: it is skipped with the reason on every other head.

Two more things are this head's alone, on `HttpTestContext` itself. `LeaveOutOfNextForm("title")` sends the next
form without that field, as a request written by hand would: the app gets no value for it, not an empty one.
`Loads` counts the pages loaded so far, so a form that was sent is told from one the browser's own check stopped:
the number is the same after a click that sent nothing. `bruinet spec ask` uses both to ask an app the cells of a
screen ([typed tables](../spec/table-formats.md)).
