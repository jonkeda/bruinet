# Random Walks On Two Apps

Scenarios ask what somebody thought to ask. A **random walk** asks the rest: a sequence of a suite's own actions,
picked at random, done on the old app and on the new one from the same start, and compared after every action. Nobody
writes an expected answer. The old app is the oracle.

It finds what a single request cannot: an answer that is only wrong after something else was done first.

```csharp
var actions = new[]
{
    new WalkAction<MyApp>("open the posts", app => app.Open("/")),
    new WalkAction<MyApp>("log in as test", app => app.LogIn("test", "test")),
    new WalkAction<MyApp>("write a post without a title", app => app.Write(string.Empty)),
};

var result = TwoAppWalk.Run(actions, oldApp, newApp,
    start: app => app.Reset(),          // before each walk, on each app: the same data, nobody signed in
    data: _ => ReadTheRows(),           // optional: what the app left in its data, compared after every action
    options: new WalkOptions { Walks = 30, MaxLength = 10 });

Assert.True(result.Same, result.ToString());
```

| Part | What |
|---|---|
| An action | Its words, and a function that does it on one app and gives what is seen afterwards: the status, the address, the page. Do it through the suite's page objects, so a walk does what a user can |
| `start` | Puts one app in the state every walk starts from. With an [app bridge](app-bridge.md): `state.reset` |
| `data` | What is read of the app's data after each action, as text. A handler that stores nothing, or the wrong thing, can show the same page |
| `WalkOptions` | How many walks, the most actions in one, and the seed of a run to walk again |

An action is total: it gives something to compare also when the app sent the walk elsewhere (a visitor who is sent to
the login page has no form to fill, and what is seen is that page).

## When The Apps Differ

The walk is made as short as it can be, by leaving actions out for as long as it still differs, and the result says
the walk, where it differs and the seed of the run:

```text
The apps differ on a walk of 2 actions (seed 198067893):
  1. log in as other with 'other'
  2. write a post ''
After action 2 (write a post ''):
  new: 200 / <html>…
  old: 200 /create <html>…
```

`WalkOptions.Seed` with that number walks the same walks again.

## What It Is Not

- Not a model: nothing here says what the right answer is. It holds only while the old app can be asked. For an app
  whose old version is gone, the expected state has to come from a model.
- Not a replacement for the [recorded exchanges](exchanges.md): those pin single requests byte for byte, with
  headers. A walk compares what its actions return.
- One walk at a time: both apps of a migration are on one database.
