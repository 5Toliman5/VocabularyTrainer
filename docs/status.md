# Project status

Read this first when the task is "continue", "what's next" or anything that depends on earlier work. Keep it current and short: replace outdated lines instead of appending history. Reasons behind choices are in [decisions.md](decisions.md).

**Updated:** 2026-12-27

## Where we are

- The WinForms client is finished at version 0.9.0 (git tag `v0.9.0`). It is kept as a stage of the product; no further feature work is planned for it.
- Avalonia: en, ru, de, es ([spec](../specs/localization.md)).
- Code is under `src/`, split for other platforms ([architecture](assistant/architecture.md)), on `feature/client-architecture`.
- Avalonia uses the API by default ([session](../specs/desktop-api-session.md)); tested against a stub only.
- The API and database are deployed only on the owner's machine (local IIS, `http://localhost:8080`, SQL Server). The owner applied migration 008; the pronunciation API and local models were deployed on 2026-12-27.
- Version 1.0 is meant for other people, hosted on the internet; not started.

## Next

1. [Stage 1](../specs/flashcards-stage-one.md): pronunciation backend deployed; [player](../specs/desktop-pronunciation.md) and [backfill](assistant/pronunciation.md) implemented. Backfill not run; authenticated synthesis and real Desktop playback unchecked. Grading, targets and FSRS follow. Decks await the owner's eye ([spec](../specs/desktop-decks.md)).
2. Server readiness for the launch: stages 1–2 of [public-launch.md](../specs/public-launch.md). Not started.
3. Installer, updates and version display wait for item 1.
4. [Local mode](../specs/offline-mode.md): stages 1–2 of 6 (data layer split, SQLite database) done; no local mode yet.

The owner chooses the order; do not start a new item unasked.

[Product direction](product.md); [research](research/README.md), no learner study yet.

## Waiting for the owner

Hosting and monthly budget, domain, email delivery service, whether Russia is a launch market, privacy-policy publisher and contact, code signing for the installer.

## Not verified

- Spanish: no native-speaker or full screen check.
- Avalonia on a real server: restart, both algorithms, email codes (`LiveApiTests`).
- Decks page: revised paper faces and input layout await the owner's review; flight smoothness not measured.
- My words catalogue: live window, real API and physical DPI ([spec](../specs/desktop-words-catalog.md)).
- Avalonia client: typewriter table, top bar and keys unchecked in a real window; brightness of the evening and night tables on a real display; touch screen; 125–200 % scaling by hand; smoothness on a visible window. `--demo`, 2026-12-26, GPU shared: median frame as the prototype's (25 ms), worst about 125 ms (70–100) in the first deal or flip.
- WinForms 0.9.0: tab-switching overlap; 100% and 150% layouts; SM-2 deck settings and undo by hand.
- WinForms across monitors of different DPI ([technical-debt.md](technical-debt.md)).

## Postponed

Import and export of words.
