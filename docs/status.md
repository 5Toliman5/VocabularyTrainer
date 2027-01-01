# Project status

Read this first when the task is "continue", "what's next" or anything that depends on earlier work. Keep it current and short: replace outdated lines instead of appending history. Reasons behind choices are in [decisions.md](decisions.md).

**Updated:** 2026-12-30

## Where we are

- WinForms is complete per the owner and frozen; `winforms-v1.0.0` is not tagged. It is local only; the tag `v0.9.0` is the last server-based version, which the current API no longer serves.
- Avalonia Desktop has server and local modes, pronunciation (server mode) and en, ru, de, es.
- Code is under `src/`, split for other platforms ([architecture](assistant/architecture.md)).
- API and database run only on the owner's machine (local IIS, `http://localhost:8080`, SQL Server), with migrations up to 015.
- The owner reports text cards with pronunciation, real API and live interface checks complete; spec checkboxes were not rechecked one by one.
- A reset code reached Gmail via personal Gmail SMTP on 2026-12-29; other mail providers are unchecked.
- Version 1.0 is for other people on a hosted server; not started.

## Next

All non-AI features first, AI afterwards ([plan and list](product.md)). Deployment and other platforms: in sequence or in parallel, undecided. The owner chooses the order; do not start a new item unasked.

- [Desktop local mode](../specs/offline-mode.md): stages 1–5 done; finish acceptance on the current machine (clean Windows waived).
- [Desktop offline installer](../specs/desktop-offline-installer.md): interactive setup and closing a running app for an update passed on the current machine; replacement of changed app files remains unchecked.
- [Public launch](../specs/public-launch.md): stages 1–2 are done (deletion passed against a real local server without a visible window). Stage 3: own setup and updates done; Store packaging waits for the launch. Next is stage 4, the server (needs hosting and a domain).
- [Cards](../specs/flashcards-stage-one.md): stage accepted by the owner. [Audio cards](../specs/audio-cards.md): server done, Desktop next.
- [SM-2 removal](../specs/remove-sm2.md), [Leitner](../specs/leitner.md): done.
- [Reminders](../specs/reminders.md): server and Desktop done; unchecked in an installed build.
- Other platforms: no specification yet.

## Waiting for the owner

Hosting and monthly budget, domain, email delivery service, whether Russia is a launch market, privacy-policy publisher and contact, code signing for the installer, production rights for the Silero voices (noncommercial now, [spec](../specs/pronunciation-backend.md)).

## Not verified

- Spanish: no native-speaker or full screen check; [translation suggestions](../specs/translation-suggestions.md) have limited live checks and unmeasured coverage.
- Desktop local mode: live scenarios with network unavailable remain to be checked; clean Windows without .NET was not tested ([spec](../specs/offline-mode.md)).

## Postponed

Import and export of words.
