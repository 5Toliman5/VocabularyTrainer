# Client architecture: shared libraries, folders, SOLID

**Status:** implemented

**Updated:** 2026-12-27

## Problem and goal

Android, iOS and web with the same design come later. Now screens, images, texts and the Windows start-up sit in one application `Desktop`, theme specifics are spread over screens as flags, and architecture rules are not checked. Goal: shared code lives in libraries, a platform adds only its start-up and its storage, and crossing a boundary fails a test.

## Scope and decisions

- In scope: new `src/` folders, renaming `WinApp` to `WinForms`, splitting `Desktop` into libraries, removing SOLID violations in the new client and on the server, a register of the departures that stay, architecture tests.
- Out of scope: Android, iOS and web projects; a phone layout; changes of appearance; splitting into repositories and NuGet packages; refactoring WinForms (frozen: only the move and the name).
- Business rules moving to the server are described in [server-owned-rules.md](server-owned-rules.md).

## Target structure

```
src/server/          Api, Application, Domain, DataAccess, Infrastructure, Database
src/shared/          Common, Api.Contract                 (needed by server and clients)
src/clients/shared/  Client.Core, ApiClient               (any .NET client)
src/clients/app/     Presentation, Ui, SampleData         (the shared application)
src/clients/windows/ Desktop, WinForms                    (what exists on Windows only)
```

| Project | Holds | Must not depend on |
| --- | --- | --- |
| `Presentation` | screen models, texts, view settings, ports (`IDialogs`, `ITrainingStage`) | Avalonia, Windows, `Ui` |
| `Ui` | screens, table, styles, images, application composition | Windows API, `SampleData`, `Desktop` |
| `SampleData` | clients over in-memory data | `Ui` |
| `Desktop` | window, DPAPI, `appsettings.json`, frame measurement | — |

A mobile application will reference `Ui` and supply its own `ITokenStore`, server address and entry point.

## Scenarios and acceptance criteria

- [x] AC1. Projects are in the folders above; build, tests, CI and `deploy-api.ps1` use the new paths.
- [x] AC2. `Presentation` and `Ui` do not reference Windows code; a test fails when the dependency table is violated.
- [x] AC3. A new tab is added by one page description and a factory, without new `switch`es.
- [x] AC4. A new theme is one description; screens and table do not compare a theme by name.
- [x] AC5. Models of other screens do not depend on `TrainingViewModel` to report changes.
- [x] AC6. Every departure that stays is recorded with its reason in `docs/assistant/architecture-exceptions.md`; a too large file outside the list fails a test.
- [x] AC7. Appearance and behaviour did not change: Desktop and WinForms tests pass.

## Implementation plan

1. Move with `git mv`, rename WinForms, paths in projects, solution, scripts, CI and documentation. Check: build and tests.
2. Split `Desktop`: namespaces, resources, images, `casino.py`. Check: Desktop tests, Release build.
3. SOLID: a page registry, a description of a theme and table scene, a port for deck changes, card styling instead of mutable statics.
4. Architecture tests and documents.

This specification does not affect the API, data or security. The user's settings and token stay in the former files in `%LOCALAPPDATA%\VocabularyTrainer.Desktop`.

## Verification of the result

| Criterion | Check | Result |
| --- | --- | --- |
| AC1, AC2, AC6 | architecture tests in `UnitTests`, Release build | Done 2026-12-27: UnitTests 389/389 |
| AC3–AC5 | code and Desktop tests; the theme is also checked by a test for comparison by name | Done |
| AC7 | Desktop 91 (2 with a live API skipped), WinForms 136/136, test snapshots reviewed selectively | Done without a window: not checked in a real window |
