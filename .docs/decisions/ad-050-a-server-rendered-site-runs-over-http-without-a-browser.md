# AD-050: A Server-Rendered Site Runs Over HTTP Without A Browser, And The Browser Judges The Gate

`Bruinet.Html.Http` is a third implementation of Html's interfaces (`IHtmlDriver`, `IHtmlElement`,
`IHtmlTestContext`, AD-010): pages fetched over HTTP and read as HTML with AngleSharp. A link is a GET,
a submit button sends its form, redirects are followed, cookies and a history are kept. Page objects,
controls and feature files run on it unchanged; only the fixture chooses, by `BRUINET_HEAD=http`
(`WebHeads`, AD-030). The browser head runs every gate.

It behaves as a browser where it can, so a scenario without a tag means the same on both heads: the
browser's form checks (`required`, a type, `pattern`) stop a form here too. What only script could
answer ends the call with `NeedsBrowserException` (`IEndsCall`): layout, styles, `Evaluate`, a click on
an element with an inline handler, a form with `onsubmit`, a click on what is no link, button or form
control. `BrowserOnlyException` of the bUnit head derives from it.

The head does one thing no browser does: a page object's `SkipNextFormChecks()` sends the next form as
it is, which is how the server's own check is reached. Its scenario is tagged `@http` and is skipped
with the reason on every other head, as `@browser` is skipped on every head without a browser.

A value of `BRUINET_HEAD` that names no head is refused by `WebHeads.Current` and `Parse`, so a suite's
fixture fails with the message. Listing tests does not fail on it (`CurrentOrBrowser`, `TryParse`).

**Why:** a suite for an app of form posts and a session cookie had two findings. The `api` head does not
apply to it: there is no API. And a browser cannot reach the server's "is required" answers: six
statements of that app stayed untested. On this head its 18 scenarios run in 4 s against 7 s in a
browser, and both heads together reach 177 of its 178 statements. For a migration the head also runs
the same scenarios against the old app and the new one, since it needs only an address.

**Ruled out:**
- sending forms unchecked by default: simpler, and the same scenario would mean two things on two heads;
- changing the browser head's `Submit` to skip the checks: it would stop behaving as a user's click;
- AngleSharp's own loader and cookie handling: the head's own `HttpClient` gives the status, each
  redirect in the step log, the allowed-hosts guard and a cookie jar a reset can empty;
- running Bruinet's control contracts on it: their pages are Blazor components that are ready only once
  script has run. The head has its own tests against a small server-rendered site.

**The project earns its place by AD-026's R3:** AngleSharp stays out of every suite that only drives a
browser. The locator translation it shares with the bUnit head is one source file compiled into both
(`src/Shared/Html.Dom`), not an assembly.

**Broken when:** a page object, control or phrase needs a change to run on this head; `Bruinet.Html`
references AngleSharp; a member only a browser can answer returns a guess instead of ending the call; a
form with a failing check is sent without `SkipNextFormChecks`; or a gate passes on this head alone.
