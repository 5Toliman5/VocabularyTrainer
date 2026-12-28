# Project status

Read this first when the task is "continue", "what's next" or anything that depends on earlier work. Keep it current and short: replace outdated lines instead of appending history. Reasons behind choices are in [decisions.md](decisions.md).

**Updated:** 2026-12-28

## Where we are

- The WinForms client is finished at version 0.9.0 (git tag `v0.9.0`). It is kept as a stage of the product; no further feature work is planned for it.
- Avalonia: en, ru, de, es ([spec](../specs/localization.md)).
- Avalonia card appearance was reworked ([spec](../specs/desktop-card-appearance.md)) on branch `feature/card-appearance`, not committed.
- Code is under `src/`, split for other platforms ([architecture](assistant/architecture.md)).
- Avalonia uses the API by default ([session](../specs/desktop-api-session.md)); the owner confirms the real-server checks are complete.
- The API and database are deployed only on the owner's machine (local IIS, `http://localhost:8080`, SQL Server). The owner applied migration 008; the pronunciation API and local models were deployed on 2026-12-27.
- Version 1.0 is meant for other people, hosted on the internet; not started.

## Next

1. [Local mode](../specs/offline-mode.md): stages 1–3 of 6 (data layer, SQLite database, `Client.Local`) done; next is stage 4, the mode choice and data tab in Desktop. No application offers the local mode yet.
2. Server readiness for the launch: stages 1–2 of [public-launch.md](../specs/public-launch.md). Not started.
3. Installer, updates and version display.

The owner reports that the first card stage, real API checks and live interface checks are complete; the detailed specifications may still need reconciliation.

The owner chooses the order; do not start a new item unasked.

[Product direction](product.md); [research](research/README.md), no learner study yet.

## Waiting for the owner

Hosting and monthly budget, domain, email delivery service, whether Russia is a launch market, privacy-policy publisher and contact, code signing for the installer.

## Not verified

- Spanish: no native-speaker or full screen check.
- WinForms 0.9.0: tab-switching overlap; 100% and 150% layouts; SM-2 deck settings and undo by hand.
- WinForms across monitors of different DPI ([technical-debt.md](technical-debt.md)).

## Postponed

Import and export of words.
