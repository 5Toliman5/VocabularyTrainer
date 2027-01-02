# Local mode without a server

**Status:** testing accepted by the owner on 2027-01-02; unchecked scenarios are recorded below. Desktop has local mode, WinForms 1.0.0 works only locally

**Updated:** 2026-12-29

## Problem and goal

Both Windows clients work only through the HTTP API: without a server one can neither sign in nor train. A mode is needed where a Windows user works with a local database without network, server or DBMS installation, and the rules stay the same as in the API: the same `Application` services run.

## Scope and decisions

- In scope: local database, decks, words, training with both algorithms, "Back", backup and restore.
- Out of scope: synchronization, moving words from a server, database encryption, other OSes, installer.
- The first version of local mode has no [pronunciation](pronunciation-backend.md) (owner's decision), the button is not shown. The pronunciation job on writing a word is queued through `IPronunciationOutbox`; in SQLite it does nothing.
- **Avalonia:** two modes, server and local. **WinForms:** local only, server code is removed from it; the former version stays under the tag `v0.9.0`.
- **No sign-in:** the database belongs to the Windows user because it lies in their profile. It is not bound to the SID, so a copy can be restored on another computer.
- **One file for both clients:** `%LOCALAPPDATA%\VocabularyTrainer\vocabulary.db`. The `--data <folder>` key sets another place for development and tests.
- A new database is like a new account on the server: no decks.

### Structure

```
Desktop, WinForms → Client.Core
                      ├─ ApiClient (HTTP, Desktop only)
                      └─ Client.Local → Application → Domain ← DataAccess ← DataAccess.Sqlite
                                                              DataAccess ← DataAccess.SqlServer ← Api
```

| Part | What is in it |
| --- | --- |
| `DataAccess` | context, configurations, repositories, `ISqlDialect`, `IPronunciationOutbox`; only `EntityFrameworkCore.Relational` |
| `DataAccess.SqlServer` | `SqlServerDialect`, everything in T-SQL (pronunciation, sign-in repositories), registration for the API |
| `DataAccess.Sqlite` | dialect, collation and functions, own model settings, migrations |
| `Client.Local` (`src/clients/shared/`) | `IWordsClient`, `IDecksClient`, `ITrainingClient`, `IAlgorithmCatalog`, `IAccountClient`; database preparation, copies |
| `Client.Core` | `IAccountClient` and `SessionExpiredException` move here from `ApiClient` |

`Client.Local` is the only client project allowed to reference server ones. `Presentation` and `Ui` do not know about them.

### Local client

- Every call gets its own DI scope (and its own `DbContext`): screens access data at the same time.
- SQLite runs queries synchronously, so calls leave the UI thread.
- Locally only `AddApplicationCore` is needed (words, decks, training, algorithms), without authorization.
- There is one user: created at first start through `IUserRepository` with the Windows user name and identity `local`.
- `AlgorithmsSeeder` fills the algorithms.
- The client repeats what the API layer does now: converts models (including `repeatGrades`, `hasSchedule`, `cardBack`), returns models the same as `ApiClient` does (`DateModified` in UTC, `DateAdded` in local time, only the main translation in a list row, a failed `Result` always has a code), passes the start of the local day, checks page number and size (now contract attributes).

### SQLite differences

| What | Decision |
| --- | --- |
| `Contains` is case sensitive | search goes to `ISqlDialect`; SQLite has its own case-insensitive function |
| `NOCASE` knows only Latin | own collation (case-insensitive, accent-sensitive) for deck names, words and translations; registered on every connection; `REINDEX` after migrations. A column collation does not carry out of a subquery, so sorting by translation is also in `ISqlDialect` |
| no `GETUTCDATE()` | dates are set by code, not the database: `DateModified` protects against overwrite and must read exactly as written |
| dates read without `Kind` | a UTC converter in the SQLite model |
| row locks not needed | a SQLite transaction already takes the whole write; the dialect only reads |
| two processes on one database | WAL and waiting for the lock |

The "case-insensitive but accent-sensitive" behaviour was verified by the same `TextRulesTests` on SQLite and on SQL Server in a container (default collation); the collation of the working server was not looked at separately.

### Versions and copies

The schema version is not tied to the application number or API version.

- The schema is led by EF Core migrations in `DataAccess.Sqlite`; once in `develop`, migrations are only added.
- At start: all applied, work; new ones exist, first a copy `vocabulary.db.<last applied>.bak` (three are kept), then migrate; the database has an unknown migration, the application asks to update and does not change the file.
- The file is marked `PRAGMA application_id`: the application does not open a foreign database and does not accept it on restore.
- Migration and restore require that no other instance or client holds the database (a lock file next to it); otherwise they ask to close it.
- Copies are made by SQLite means, not by copying the file: in WAL part of the data lies separately.
- Restore first saves the current database; an old copy is migrated, a newer one rejected.
- A model change is now done twice: SQL Server (SSDT and script) and a SQLite migration. A test fails if the SQLite model diverged from migrations.

### Future Avalonia synchronization

Nothing is added for it now, numeric IDs stay. Before the first synchronization no deletion history is needed: the first one merges the current state, and global identifiers and deletion marks will then be added by a migration filling existing rows. Answers already have `ReviewId` (GUID) and time. How to match words and resolve conflicts a separate specification decides.

### Clients

- **Desktop:** the sign-in screen and the account tab (a signed-in user has no sign-in screen) have "Without an account, on this computer"; the saved sign-in stays. The choice is remembered in settings; changing the mode recreates the DI provider and `AppRoot` (screens ask for it through a port in `Presentation`). Locally the account tab is replaced by a data tab: copy, restore, go to sign-in (the local database stays). Deck backs remembered on the computer are stored separately per mode: deck numbers differ. Theme and language are shared.
- **WinForms:** sign-in, account tab, token store, `ApiBaseUrl` and the reference to `ApiClient` are removed; database preparation instead of sign-in; a data tab instead of the account tab; logs go to `%LOCALAPPDATA%\VocabularyTrainer`.
- Database errors (busy, open by another client, damaged, newer than the application, foreign) are reported by `Client.Local` with the type `LocalDataException`; clients give texts in all their languages. Clients get copy and restore through `ILocalData`. A damaged file is not overwritten; restore over it first saves its copy.

## Scenarios and acceptance criteria

- [ ] AC1. Without network and server Desktop (local mode) and WinForms open without a sign-in form; the database is created by itself, the first deck can be created from the interface.
- [ ] AC2. Decks and words: adding, changing, deleting, search and errors (duplicate, stale edit) are the same as through the API.
- [ ] AC3. `WeightBased` and `Sm2` change parameters the same way; a repeated `ReviewId` is not applied twice; "Back" returns the former state.
- [ ] AC4. Search and name uniqueness are case-insensitive for Latin and Cyrillic; sorting is right for Cyrillic and umlauts.
- [ ] AC5. Changes made in one client are visible in the other; simultaneous work does not damage data.
- [ ] AC6. A schema update makes a copy and keeps data; the application does not change a newer or foreign database.
- [ ] AC7. A copy can be saved to a chosen file and restored from it.
- [ ] AC8. Desktop server mode and the API work as before; changing mode does not mix data.
- [ ] AC9. Local mode makes no network requests.
- [x] AC10. The self-contained `win-x64` build runs on the current machine. The owner declined a check on a clean Windows; a start without installed .NET and administrator rights remains unconfirmed.

## Implementation plan

Start after pronunciation reaches `develop`: it changes the same files (`WordRepository`, data layer registrations, `AppServices`). Every stage is a separate PR into `develop`.

1. **Split the data layer.** `DataAccess` without a provider, `DataAccess.SqlServer`, search in `ISqlDialect`, splitting `AddApplication`. API behaviour does not change; the check is the existing tests, integration ones included.
2. **SQLite.** `DataAccess.Sqlite`, the first migration, a new project `tests/VocabularyTrainer.LocalTests` (without Docker), a CI step. Also here tests of search, case, dates and concurrent editing: they confirm or change the decisions of the table above.
3. **`Client.Local`.** Adapters, database preparation, versions and copies; moving `IAccountClient` into `Client.Core`. Shared client scenarios run against the local implementation and against `ApiClient` with a real API (`IntegrationTests`).
4. **Desktop.** Mode choice, data tab, texts in four languages.
5. **WinForms.** Local mode only, data tab, tests, version 1.0.0.
6. **Acceptance.** Local Desktop scenarios and a self-contained build on the current machine. The check on a clean Windows was cancelled by the owner.

Stages 1–3 update `AGENTS.md` (the exception to the rule on server assemblies, test commands), `docs/assistant/database.md` (two schemas), the dependency table and architecture tests.

- API and compatibility: the contract does not change.
- Data: the SQL Server schema does not change.
- Security: local data is protected only by Windows account rights.

## Verification of the result

| Criterion | Check | Result |
| --- | --- | --- |
| AC2–AC4, AC6 | `LocalTests`, shared client scenarios | Done 2026-12-28: `tests/Shared/ClientScenarios.cs` passes the same locally and over HTTP; the copy before an update was checked on a substituted migration list (there is one real migration so far) |
| AC1, AC5, AC7, AC9 | client tests and a manual run without network | Partly: in live windows of two self-contained applications on a separate database WinForms created a deck and a card, Desktop showed the card and recorded an answer, WinForms showed the answer counter; `LocalTests` checks two clients in one process. On 2026-12-29 nine `Desktop.Tests/LocalModeTests` passed: mode choice, first deck, copy and restore of real SQLite with a test file dialog. In Desktop on the current machine an empty separate test database was saved and restored through system dialogs; the application reported success and reopened. On 2027-01-02 the ten LocalModeTests passed while Wi-Fi was disconnected. An isolated installed build created a deck and card while connected; an offline-only publish started with that database while Wi-Fi was disconnected. In its live window, flipping, grading and adding a second card worked; the exact network state throughout those actions was not recorded. Wi-Fi was reconnected afterwards. The remaining AC1/AC5 scenarios are not checked. |
| AC8 | existing Desktop and API tests | Done 2026-12-28 for Desktop: server mode tests pass, deck backs are stored separately |
| AC10 | manual start on the current Windows | Both win-x64 self-contained builds started on the current machine; hostfxr, hostpolicy and coreclr loaded from the publish folders. By the owner's decision there is no check on a clean Windows; a start without .NET and administrator rights is not confirmed |
