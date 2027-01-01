# Avalonia: real API and session

**Status:** implemented; the owner reported the checks complete (2026-12-29), separate items were not re-checked

**Updated:** 2026-12-26

## Problem and goal

`Program` always creates `FakeBackend`, `AppServices` registers only fake clients: cards and progress disappear on close. Goal: an ordinary Avalonia start on the existing API with a saved session. These are items 1–2 of the [stage plan](flashcards-stage-one.md), client part.

Replacing the registration alone is not enough: `AddApiClient` registers `AccountClient` as scoped, while `AppRoot` took it from the root and created a new scope after sign-in, so the new screen would lose authorization.

## Scope and decisions

- In scope: API address configuration, demo data mode, storing the refresh token through DPAPI, scope lifetime, retry when the server is unavailable, client fixes without which a real server works wrongly.
- Out of scope: server, SQL, wire contract, public client interfaces, `WordTrainerService`, gestures, algorithms, schedule, pronunciation, FSRS, learning targets, redesign.
- An ordinary start always goes to the server. Demo data only explicitly: `--sample-data` (and the measuring `--demo <file>`); `--signed-out`, `--slow`, `--offline` work only with them. Demo settings are written to a separate file so that demo deck numbers do not mix with real ones.
- The address is in `appsettings.json` next to the program (`ApiBaseUrl`), overridden by `--api <url>`. Without a usable address the program explains that and shows no demo data.
- The refresh token is encrypted with the Windows user's DPAPI in `%LOCALAPPDATA%\VocabularyTrainer.Desktop\session-<address hash>.dat`: the token of one server does not go to another. The file is separate from WinForms, otherwise rotation by one client would sign the other out. Outside Windows the session is not saved.
- One scope is one account: from restore or sign-in to sign-out. A new scope is created only at start and sign-out.
- Continuing the same unfinished batch after a restart is not required.

## Scenarios and acceptance criteria

- [x] 1. An ordinary start uses the real API at the configured address; with the server unavailable there is no demo data.
- [x] 2. The refresh token is stored encrypted, survives a restart and rotates; neither password nor token gets into resources and settings.
- [x] 3. After sign-in the screens work in the same session; a real sign-in has no demo code hint.
- [x] 4. Sign-out and account change do not carry over the previous user's token and data.
- [x] 5. A rejected session returns to sign-in with an explanation; a temporarily unavailable one keeps the token and offers a retry without restart.
- [x] 6. Without a connection training and "My words" show the reason and a retry button, not an empty dictionary.
- [x] 7. Repeating an answer after a break uses the same `ReviewId`; undo deletes exactly that answer; in SM-2 `Again` returns the card to the batch.
- [x] 8. Editing a stale word does not overwrite someone else's change and is explained.
- [x] 9. The "to date" filter includes the whole day (the server compares moments, not days).
- [ ] 10. On a real server: sign-in → deck and word → search and edit → answer and undo → restart → data in place, for both algorithms.

## Implementation plan

- Desktop: `AppServices.BuildForServer`, `ClientConfig`, `Session/DpapiTokenStore`, `appsettings.json`; `AppRoot` holds one scope per account.
- Network failures: shared handling in `ActionRunner`, retry at sign-in, on the table and in the word list.
- ApiClient, API and data: not affected.

## Verification of the result

Marks 1–9 are confirmed by client tests against a stub and a temporary folder, not a real server.

| Criterion | Check | Result 2026-12-26 |
| --- | --- | --- |
| 1, 3–8 | `ServerSessionTests`: real HTTP clients and `AppRoot` against `StubApi` | Passed |
| 1, 2 | `SessionStorageTests`: server address, DPAPI on a temporary file | Passed |
| 9 | `ServerSessionTests.TheDateFilter_TakesTheWholeLastDay` | Passed |
| All together | `dotnet test`: Desktop.Tests 72 passed and 2 skipped, UnitTests 366; Desktop Release build | Passed |
| Part of 5 on the dev API | A one-off run without an account: someone else's saved token rejected and deleted, sign-in of a non-existing user rejected | Passed |
| 10 | `LiveApiTests` | **Not run**: no account, and the registration code comes by e-mail |

## How to run criterion 10

The API is running, the account is a test one. The test creates `vt-smoke-…` decks and deletes them; it does not touch the application's saved session.

```powershell
$env:VT_LIVE_API = "http://localhost:8080"; $env:VT_LIVE_LOGIN = "<email>"; $env:VT_LIVE_PASSWORD = "<password>"; dotnet test --project tests/VocabularyTrainer.Desktop.Tests -- --filter-class "*LiveApiTests"
```

Left to do by hand in the window itself: registration and password reset by e-mail, linking an e-mail, "sign out everywhere", closing and starting the program again.
