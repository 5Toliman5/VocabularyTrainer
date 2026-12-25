# Project status

Read this first when the task is "continue", "what's next" or anything that depends on earlier work. Keep it current and short: replace outdated lines instead of appending history. Reasons behind choices are in [decisions.md](decisions.md).

**Updated:** 2026-12-25

## Where we are

- The WinForms client is finished at version 0.9.0 (git tag `v0.9.0`). It is kept as a stage of the product; no further feature work is planned for it.
- The API and database are deployed only on the owner's machine (local IIS, `http://localhost:8080`, SQL Server). Migrations up to 006 are applied there.
- Version 1.0 is meant for other people, with the server hosted on the internet. Nothing of that is implemented yet.

## Next

1. Prototype one screen, training, in Avalonia (table, deck, flip, discard, back) and compare it with WinForms before committing to a new client. Not started. Ask the owner for 3–5 visual references first.
2. Server readiness for the public launch, independent of the client: stages 1–2 of [public-launch.md](../specs/public-launch.md) (production settings, account deletion). Not started.
3. Installer, updates and version display belong to whichever client ships, so wait for item 1.

The owner chooses the order; do not start a new item unasked.

## Waiting for the owner

Hosting and monthly budget, domain, email delivery service, whether Russia is a launch market, privacy-policy publisher and contact, code signing for the installer.

## Not verified

- WinForms 0.9.0: whether the tab-switching overlap is gone; layouts at 100% and 150% scaling; SM-2 deck settings and undo of an SM-2 answer by hand.
- Moving the window between physical monitors with different DPI (see [technical-debt.md](technical-debt.md)).

## Postponed

Import and export of words; [offline mode](../specs/offline-mode.md).
