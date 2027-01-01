# Architecture

Where code goes, and how to extend the system without editing what already works. Departures: [architecture-exceptions.md](architecture-exceptions.md). Checked by `tests/VocabularyTrainer.UnitTests/Architecture`.

## Layout

```
src/server/            Api, Application, Domain, DataAccess, DataAccess.SqlServer, DataAccess.Sqlite, Infrastructure, Database
src/shared/            Common, Api.Contract            server and clients
src/clients/shared/    Client.Core, ApiClient, Client.Local   every C# client
src/clients/app/       Presentation, Ui, SampleData    the app on any platform
src/clients/windows/   Desktop (Avalonia head), WinForms (frozen)
tests/  design/  docs/  specs/  tools/
```

The folders of `VocabularyTrainer.sln` repeat this (without `src/`), so give a new project its folder there too.

## Who owns what

- **Server** owns every rule about data: validation, trimming, normalization, scheduling, limits, what a card may be answered with and whether it comes back. A client asks the contract, never an algorithm code. Dates leave it in UTC.
- **Presentation** owns screen state and wording: view models, texts, view settings and the ports the interface implements (`IDialogs`, `ITrainingStage`). No Avalonia.
- **Client.Core** owns client-facing service contracts, including account settings and failure classification. `Presentation` must not reference `ApiClient` or HTTP types; an adapter classifies transport failures behind `IClientFailures`.
- **Ui** owns pictures, views, the table and styles. No platform APIs.
- **A platform head** owns the window or activity, token storage, configuration and what only that system can do. Nothing reusable.
- The head supplies `IErrorLog`; shared screens must not keep a global mutable logger or choose its file path. Desktop uses `FileErrorLog`, and runs without a configured logger use a no-op implementation.

- **Client.Local** runs the server's services in the client over SQLite, so the rules above stay in one place. It answers with the models ApiClient would (local `DateAdded`, list rows with the main translation only, an error code on every failed `Result`); `tests/Shared/ClientScenarios.cs` runs against both, so add to it what screens start to rely on.

## Extending

| To add | Do | Do not touch |
| --- | --- | --- |
| Training algorithm | implement `IWordTrainingAlgorithm` (and `IScheduledTrainingAlgorithm` if it schedules), declare `HasSchedule` and `RepeatGrades` in its `Info`, register it; one entry in `AlgorithmPresentation` for its wording | services, clients' behaviour |
| Table theme | a value in `TableTheme`, a descriptor in `Look` and `Look.All`, pictures with its `Tone` | views, the table |
| Kind of table | a `TableScene` and, if deleting looks different, an `Eraser` | `CasinoTable` |
| Tab | a value in `AppPage`, a `PageDescriptor` in `Pages`, its view and view model | `ShellView` |
| Platform (Android, iOS, browser) | a new head: derive `App`, register `AddApiClient`, `AddScreens` and an `ITokenStore` | Presentation, ApiClient |

## What a new platform still needs

The shared libraries are platform neutral, but these are not done:

- The table is laid out on a 1440×900 coordinate surface and scaled. That suits tablets and browsers; a phone held upright needs its own `TableScene` and arrangement.
- Pictures are masters at twice that size (cloth 3520×2240). Phones should ship smaller copies of them, produced from the same Blender scenes, not separately drawn art.
- A browser needs its origin in `Cors:AllowedOrigins` and its own token storage.
- A client not written in C# generates its contract from `openapi-v1.json` ([tools](../../tools/README.md)) and repeats only what Presentation does: wording and screen state.

## Reuse

Code used by two heads belongs in a library under `src/clients/app` or `shared`; copying it into a head is a defect. The libraries reference each other only downwards, so each can later become a NuGet package or its own repository.

Architecture tests check project references, selected source patterns and exact paths of long-file exceptions. They are guardrails, not a proof of SOLID or of all transitive dependencies: review new responsibilities, alternate syntax and new packages as well. Split screens by responsibility rather than moving methods to partial files that retain the same state and dependencies.
