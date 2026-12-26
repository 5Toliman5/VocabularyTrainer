# Project status

Read this first when the task is "continue", "what's next" or anything that depends on earlier work. Keep it current and short: replace outdated lines instead of appending history. Reasons behind choices are in [decisions.md](decisions.md).

**Updated:** 2026-12-26

## Where we are

- The WinForms client is finished at version 0.9.0 (git tag `v0.9.0`). It is kept as a stage of the product; no further feature work is planned for it.
- The API and database are deployed only on the owner's machine (local IIS, `http://localhost:8080`, SQL Server). Migrations up to 006 are applied there.
- Version 1.0 is meant for other people, with the server hosted on the internet. Nothing of that is implemented yet.

## Next

1. [Text cards and pronunciation](../specs/flashcards-stage-one.md), then audio cards. Avalonia screens work on fakes ([parity](../specs/desktop-parity.md)); real API/session/persistence and pronunciation are missing. Next implementation: real API, existing-flow checks, then gradual grading/target-model work, pronunciation and FSRS. Deck editor/flight and twelve backs are merged into develop and await the owner's eye ([decks](../specs/desktop-decks.md)); UI sounds are separate.
2. Server readiness for the public launch, independent of the client: stages 1–2 of [public-launch.md](../specs/public-launch.md) (production settings, account deletion). Not started.
3. Installer, updates and version display belong to whichever client ships, so wait for item 1.

The owner chooses the order; do not start a new item unasked.

[Product direction](product.md): WeightBased remains basic; scheduled practice is optional. Card stages are accepted; the [plan](../specs/flashcards-stage-one.md) distinguishes existing code, missing work and unchecked scenarios. [Research](research/README.md) informs the work; no learner study yet.

## Waiting for the owner

Hosting and monthly budget, domain, email delivery service, whether Russia is a launch market, privacy-policy publisher and contact, code signing for the installer.

## Not verified

- Decks page: the owner has not seen it; the flight was checked only as headless frames, its smoothness not measured.
- Avalonia client: the owner has not seen the new screens, buttons or tables (built without the sketch gate, at their choice); brightness of the evening and night tables on a real display; touch screen; 125–200 % scaling by hand; smoothness on a visible window. In the `--demo` run on 2026-12-26 with the GPU shared, the median frame equals the prototype's (25 ms), the worst is higher (about 125 ms against 70–100) in the first deal or flip.
- WinForms 0.9.0: whether the tab-switching overlap is gone; layouts at 100% and 150% scaling; SM-2 deck settings and undo of an SM-2 answer by hand.
- Moving the window between physical monitors with different DPI (see [technical-debt.md](technical-debt.md)).

## Postponed

Import and export of words; [offline mode](../specs/offline-mode.md).
