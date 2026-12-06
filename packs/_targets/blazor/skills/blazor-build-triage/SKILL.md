---
name: blazor-build-triage
description: Work out why a Blazor target's build or one of its checks fails - the compiler, analyzers as errors, the code style in the build, dotnet format, an architecture test, the tests or their stamp - and fix the cause in the right place, without weakening the check. Use when dotnet build, dotnet test or dotnet format fails in a Blazor target, when tempted to add a pragma, a suppression or a NoWarn, or when the tests pass but no tick is set.
---

# A failing build or check

Every check of the target holds a rule of the target state. Find which rule the failure is about first.

## Which check, and what it means

| It fails in | It means | Do |
|---|---|---|
| The compiler, a type from a project the layer may not use | A layer uses what it may not | Move the code; never add the reference |
| An analyzer, as an error (`CA…`, `IDE…`) | Every warning is an error here | Do what it says. A suppression needs a comment that says why this place is different, on the line, not in the project |
| `dotnet format --verify-no-changes` | The format | `dotnet format`; then look at scripts that matched the old text |
| An architecture test (render mode, layers, the bridge's name, the moved files) | A rule of the target state | The code is wrong, not the test. A change of the rule is a decision first |
| A build started by `dotnet test` of another solution fails, or the app never answers | The SDK's paths of the outer run were passed down (`MSBuildExtensionsPath`, `MSBuildSDKsPath`; seen once) | Start the build without those two variables, so the folder's `global.json` picks the SDK |
| The tests pass, but no tick is set and no known difference is held | The results are not stamped | Run the tests through `bruinet migrate target-tests` after the last change |
| A test of a page against a recording | The page differs from the old answer | Read the difference: what the old framework writes for itself is a known difference; anything else is the page's |

## Steps

1. **Read the first error**, not the last.
2. **Name the rule** it holds.
3. **Fix the cause**, then run the whole check again.

## Never

- `NoWarn`, `#pragma warning disable` or `[SuppressMessage]` without a reason at the place.
- Change a test of the target state to make code pass.
