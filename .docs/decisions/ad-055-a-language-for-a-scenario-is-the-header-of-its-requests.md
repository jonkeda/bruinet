# AD-055: A Language For A Scenario Is The Header Of Its Requests, Not The Browser's Locale

**Decided:** `AskIn(language)` changes the `Accept-Language` of every request of the context from then on, on every
web head, and `AskIn(null)` puts back what the context started with. In a browser each request is rewritten on its
way out while a language is set. The browser's own locale (what the page's script reads as the language, how it
formats a date) stays what the context was started with.

**Why:** a server-rendered app picks its language from the header, and that is what the plain HTML head and the
browser can both do, so a scenario means the same on both. A header given to the browser's context does not replace
the one its locale sends (measured on the sample: the app still read the locale's), and a locale cannot be changed
after a context started. A context per language would lose the scenario's session.

**Ruled out:**
- a new browser context, or a new browser, to change the language within a scenario;
- a test that reads the page's script's language (`navigator.language`) after `AskIn` and expects the asked one;
- a language that stays after its scenario: the suite puts it back where it puts back the clock.

**Broken when:** the sample's `LanguageTests` differ between the heads; a scenario after a Spanish one is asked in
Spanish; or `AskIn` restarts the context and the session is gone. Known price: a routed context keeps no cache.
