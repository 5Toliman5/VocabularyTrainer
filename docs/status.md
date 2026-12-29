# Project status

Read this first when the task is "continue", "what's next" or anything that depends on earlier work. Keep it current and short: replace outdated lines instead of appending history. Reasons behind choices are in [decisions.md](decisions.md).

**Updated:** 2026-12-29

## Where we are

- WinForms 0.10.0 is local-only and is the final feature state chosen by the owner; further development requires an explicit request. Acceptance checks below remain open. The server version is git tag `v0.9.0`.
- Avalonia: en, ru, de, es ([spec](../specs/localization.md)).
- Avalonia card appearance was reworked ([spec](../specs/desktop-card-appearance.md)).
- Code is under `src/`, split for other platforms ([architecture](assistant/architecture.md)).
- Avalonia uses the API by default ([session](../specs/desktop-api-session.md)); the owner confirms the real-server checks are complete.
- The API and database are deployed only on the owner's machine (local IIS, `http://localhost:8080`, SQL Server). The owner applied migration 008; the pronunciation API and local models were deployed on 2026-12-27.
- Version 1.0 is meant for other people, hosted on the internet; not started.

## Next

1. [Local mode](../specs/offline-mode.md): stages 1–5 of 6 done; stage 6 started: both clients exchanged a card and review through one test database in live windows, and self-contained builds ran on this machine. File-dialog restore and a clean Windows without .NET remain to be checked.
2. Server readiness for the launch: stages 1–2 of [public-launch.md](../specs/public-launch.md). Not started.
3. [WinForms x64 installer](../specs/winforms-installer.md) rebuilt with current card hints; isolated installation, reinstall and uninstall passed. Verify it on clean Windows and decide signing. Automatic updates remain unimplemented.

The owner reports that the first card stage, real API checks and live interface checks are complete; the detailed specifications may still need reconciliation.

The owner chooses the order; do not start a new item unasked.

[Product direction](product.md); [research](research/README.md), no learner study yet.

## Waiting for the owner

Hosting and monthly budget, domain, email delivery service, whether Russia is a launch market, privacy-policy publisher and contact, code signing for the installer.

## Not verified

- Spanish: no native-speaker or full screen check.
- WinForms 0.10.0: the Data tab opened in a live window; a presenter test restored a real SQLite copy and preserved the previous database. File dialogs and an actual restart still need checking.
- WinForms: tab-switching overlap; 100% and 150% layouts; gesture-hint layout and SM-2 deck settings and undo by hand. SM-2 grades, repeat, undo and early Good were checked through the presenter with a local database ([spec](../specs/train-yourself-interactions.md)).
- WinForms across monitors of different DPI ([technical-debt.md](technical-debt.md)).

## Postponed

Import and export of words.
