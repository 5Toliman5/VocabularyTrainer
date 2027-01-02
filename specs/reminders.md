# Review reminders

**Status:** testing accepted by the owner on 2027-01-02; the Windows notification and clicking it were checked from a repository build, not from an installed Velopack build.

## Goal and scope

Remind once a day that there are cards due, the same on all devices of the account. Only decks with a schedule (FSRS, Leitner): algorithms implementing `IScheduledTrainingAlgorithm` are counted, algorithm codes are not checked. WeightBased has no reminders.

The first version is Desktop on Windows, server and local modes; server and contract suit mobile clients at once. Out of scope: push (FCM, APNs, WNS), e-mail and messengers, words in the notification text, new cards in the counter, a notification per card, WinForms.

## What is shared and what belongs to a device

| What | Where stored |
| --- | --- |
| Whether reminders are on, time of day, days of week (0 is Sunday) | account (in local mode, the local database) |
| How many cards are due | the server counts from the shared history |
| Whether to show on this device, system permission | the device only |

- Off by default; the user turns it on.
- Time is by the device clock: "19:00" means 19:00 where the device is. The server stores no time zone.
- Every device where allowed shows the notification. One already shown on another device cannot be removed without push.
- If at reminder time there is nothing to review (including everything done on another device), there is no notification. Where a device cannot check that, see below.

## Server and contract

- `GET` and `PUT /api/v1/me/reminders`: `enabled`, `time`, `days`. A new table with one row per user (SQL Server and SQLite migrations), deleted with the account.
- `GET /api/v1/training/due-forecast?at=<UTC>&at=…&target=…`: for each moment (no more than 14), how many studied cards will be waiting if nothing is reviewed. The client sets the moments, so time zones and daylight saving stay on its side.
- `target` lists the targets the client can train. Desktop does not train by ear yet, and such cards must not cause a reminder.
- The count goes over all the user's decks. The schedule repository gets "how many by moment T"; now it counts only to the current time.

The changes are only additive; old clients work as before.

## Clients

The shared part (Presentation): settings, the decision "whether to show and with what number", texts in ru, en, de, es. A platform implements a port: schedule a wake-up, cancel, show a notification, open training on click.

| Platform | How | Freshness |
| --- | --- | --- |
| Windows | A Task Scheduler task of the user starts the application with `--remind` at the chosen time: without a window it asks for settings and the forecast for "now", shows the notification, exits | checked at the moment of the reminder |
| Android (later) | deferred background work, request at the moment of the reminder | checked; time approximate |
| iOS (later) | local notifications for 14 days from the forecast, recalculated on opening and after training | may remind needlessly after training on another device until the application is opened |

For iOS only server push fixes this: a separate stage after hosting appears.

Windows details:

- No permanent background process. The task is created without administrator rights and removed when reminders are turned off and the application removed.
- The task is updated when the application starts, so a time changed on another device is picked up at the next start or `--remind` run.
- A missed run (computer asleep or off) runs after switching on, the same day only.
- No network or server, not signed in: show nothing, write to the error log. Local mode needs no network.
- `--remind` uses the same saved sign-in as the open application. A cross-process lock of the token file already exists; check that the open application does not lose the sign-in after it.

## Acceptance criteria

- [ ] AC1. Settings saved on one device are visible on another; reminders are off by default; others' settings are unavailable.
- [x] AC2. The forecast counts only studied cards of scheduled decks and only requested targets; WeightBased is not counted.
- [ ] AC3. With zero cards there is no notification; with a non-zero number, one notification with it, clicking opens training.
- [ ] AC4. After training on another device Desktop sees the new number at reminder time.
- [ ] AC5. Turning reminders off, signing out and removing the application remove the task.
- [x] AC6. `--remind` with the application open does not sign the account out.
- [x] AC7. Old clients and routes keep working.

## Stages

1. Server: table, settings, forecast, local mode; OpenAPI and SDK by `tools/README.md`.
2. Desktop: settings, `--remind`, Windows notification, scheduler task.
3. With mobile clients: their port implementations.
4. After hosting, if needed: push.

## How it is done on Windows

- `Presentation/Reminders.cs`: the "whether to show" decision, the `IReminderPlatform` port; only the application registers it (`Program.cs`), so tests and demo data create nothing in the system.
- `WindowsReminders.cs`: a daily task (`schtasks`, user sign-in, no administrator rights), the application itself checks days of week; no more than one notification a day (`last-reminder.txt`).
- The notification is a WinRT toast. The application writes its name and the `vocabularytrainer:` protocol into HKCU; clicking brings the open window forward or starts the application. The address from the link is not read.
- For this Desktop and its tests build for `net10.0-windows10.0.19041.0`.
- A background start refreshes the saved sign-in. The open application takes the new token from the file only if it is of the same user (`AccountClient`).
- Signing out and removing the application remove the task.

## Not checked

- A notification from an application installed by Velopack (from a repository build, showing and opening on click were checked 2026-12-31). On 2027-01-02 an isolated offline Inno installation created a scheduled task pointing to the installed executable and isolated data and settings; turning reminders off removed it. A temporary scheduler task was also created, updated and removed by the live scheduler test.
- The task after an application update (the path in `current` must not change).
- Removing the application together with the task and registry entries.

## Check plan

Unit: the showing decision and the choice of moments; integration and local tests: settings, forecast, cascading delete; shared client scenarios: same answers in both modes. Scheduler and notification are checked by hand on an installed application.

## Stage 1 results

Checked 2026-12-31:

- `dotnet test`: UnitTests 435, LocalTests 53, IntegrationTests 130, Desktop.Tests (161, 2 skipped by the suite), WinForms.Tests 129, no failures (unit tests run after the others). Release builds of API, WinForms and Desktop without warnings.
- `openapi-v1.json` and SDK regenerated; the snapshot also has the translation suggestion route from parallel work.
- AC1: settings, defaults and saving checked in both modes; "visible on another device" follows from server storage, two clients of one account were not tested separately.
- Migration 014 applied to the local database, API deployed to local IIS; signed-in requests checked by live tests (`LiveApiTests`) on a test account.

## Stage 2 results

Checked 2026-12-31: UnitTests 439, LocalTests 54, Desktop.Tests 177 (5 skipped: live API and scheduler), IntegrationTests 131, WinForms.Tests 129, no failures; Desktop and WinForms Release builds without warnings. Creating and removing the task checked separately with `VT_LIVE_TASK=1`. One Desktop.Tests run gave 109 failures and did not repeat; the computer had little free memory at the time (cause not confirmed).
