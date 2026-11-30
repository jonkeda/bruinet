---
name: fix-run
description: Take a MAUI suite from failing to green on one device head (DevFlow, Appium or FlaUI) in small batches - run each batch under a time cap, fix every failure at its source with a proof that fails without the fix, rerun earlier batches the fix reaches, and for every finding answer why MauiHeadless did not catch it and which other heads (Windows, Android, iOS, Mac Catalyst, headless) share the weakness - then, around that, a quality pass that writes a design of at most five changes from the findings, builds the most important ones and runs the batches again. Use when asked to run all UI tests in groups and fix the failures, for a fix run or fixed run, to get a suite green on a new head or platform, or to continue one.
---

Read `.github/skills/fix-run/SKILL.md` and follow it. Its relative links (`references/`, `../`)
resolve from that folder.
