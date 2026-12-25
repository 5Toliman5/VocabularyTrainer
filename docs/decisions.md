# Decisions

What was chosen and why. Add a row when a choice closes off alternatives. To reverse one, edit its row and say what changed. Do not reopen a decision without a new reason.

| Date | Decision | Why |
| --- | --- | --- |
| 2026-11 | One account with many sign-in identities; own JWT and rotating refresh tokens ([authentication](assistant/authentication.md)) | The same account must work from WinForms, a Telegram bot and future mobile and web clients |
| 2026-11 | Audience is Ukraine and the EU, possibly Russia; email codes first, phone codes later through Telegram or Viber | Vendors differ by region, so none is hard-wired. A stub SMS sender was rejected |
| 2026-12 | API owns validation, scheduling and persistence; clients only present | A new client must not need server assemblies |
| 2026-12-25 | 1.0 is for other people and uses a hosted server, not the offline mode | Accounts and API already exist; other clients and devices need a server |
| 2026-12-25 | Import and export are postponed | Owner's priority |
| 2026-12-25 | A single click on the right half of the card still records the highest grade; the safety net is Back | Deliberate: mirrors a swipe on touch screens in future native clients |
| 2026-12-25 | Undo is done on the server, only for the latest answer of a word | The answer and the previous algorithm state are stored in one transaction, so history stays consistent |
| 2026-12-25 | Arrow keys drive training (↑ flip, → remembered, ↓ forgotten, ← back) | The earlier Space, arrow and Backspace mix was too spread out on the keyboard |
| 2026-12-25 | The "Algorithm" button and the section names stay as they are | Owner's choice after a proposal to change them |
| 2026-12-25 | WinForms is frozen at 0.9.0; 1.0 is reserved for the public launch | GDI+ draws on the CPU and has no animation system, so it cannot reach the wanted visual level |
| 2026-12-25 | The next client is planned in Avalonia, starting with a one-screen prototype | GPU rendering and animations on the same .NET, with a path to iOS and Android |
| 2026-12-25 | API versioning: additive changes stay in `/api/v1`, breaking ones go to `/api/v2` beside it; no minor versions | Old clients ignore new fields; see [compatibility](../tools/README.md) |
| 2026-12-25 | CI requires a documentation change with every code change, or a stated reason ([script](../tools/check-docs.sh)) | A written rule alone can be forgotten silently; the check cannot judge the text, only its presence |
