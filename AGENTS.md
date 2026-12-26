# AGENTS.md

Shared instructions for AI coding assistants. VocabularyTrainer is a vocabulary flashcard app: REST API, SQL Server, WinForms client.

## Where to look

Open only what the task needs:

| Question | Read |
| --- | --- |
| Where are we, what is next, what is unverified | [docs/status.md](docs/status.md) |
| Why something is the way it is | [docs/decisions.md](docs/decisions.md) |
| WinForms client: screens, training table, hotkeys, checking UI | [docs/assistant/winapp.md](docs/assistant/winapp.md) |
| Avalonia client: run, session, test, measure | [docs/assistant/desktop.md](docs/assistant/desktop.md) |
| Words, decks, review transactions, algorithms, undo | [docs/assistant/training.md](docs/assistant/training.md) |
| Sign-in, sessions, codes, secrets | [docs/assistant/authentication.md](docs/assistant/authentication.md) |
| Schema and migrations | [docs/assistant/database.md](docs/assistant/database.md) |
| Editing C# (read first), error handling | [docs/assistant/csharp-conventions.md](docs/assistant/csharp-conventions.md) |
| A feature's scope, criteria and check results | index in [specs/README.md](specs/README.md) |
| API contract, SDK, compatibility | [tools/README.md](tools/README.md) |

Search before reading, in tracked files only: `bin`, `obj` and `openapi-v1.json` are large and generated.

## Documentation is part of the work

A later session knows only what is written down. Before finishing a change, update what it made outdated:

- how something works → the reference for that area in `docs/assistant/`;
- a choice between alternatives → one row in `docs/decisions.md`;
- progress, next steps, unchecked items → `docs/status.md` (replace lines, do not append a log);
- non-trivial behaviour → its specification, and its row in the index.

Keep it cheap to read: one fact in one place and links elsewhere; record why and the non-obvious, not what the code already says. Unit tests check links, the spec index and the size of this file and of the status. CI fails a pull request that changes code and no documentation; when none is needed, its description needs a line `Docs: not needed - <reason>`.

## Git

Branch `feature/*` from `develop` and open pull requests into `develop`, never `master`. Commit and push only when asked. Releases are tags (`v0.9.0`).

## Specification-driven development

For non-trivial behavior changes, follow [specs/README.md](specs/README.md): write or update a focused specification before implementation, then keep it aligned with the outcome. Small fixes and documentation-only changes do not require a new specification. The user's requested scope and decisions take precedence.

## Build & Run

```bash
# Build C# projects (do NOT use VocabularyTrainer.sln — it includes the .sqlproj
# which requires Visual Studio/SSDT and fails with the dotnet CLI)
dotnet build VocabularyTrainer.Api
dotnet build VocabularyTrainer.WinApp -c Release

# Run the REST API (port 8080 by default in IIS; dev port depends on launchSettings.json)
dotnet run --project VocabularyTrainer.Api

# Run the WinForms desktop app
dotnet run --project VocabularyTrainer.WinApp

# Deploy API to local IIS
powershell -File deploy-api.ps1
```

Always rebuild WinApp in the Release configuration after making WinForms changes, even if a Debug build has already succeeded.

Tests use xUnit v3 on Microsoft.Testing.Platform (opted in by `global.json`) and live in `tests/`:

```powershell
dotnet test --project tests/VocabularyTrainer.UnitTests
dotnet test --project tests/VocabularyTrainer.IntegrationTests
dotnet test --project tests/VocabularyTrainer.WinApp.Tests
dotnet test --project tests/VocabularyTrainer.Desktop.Tests
```

- `UnitTests` needs nothing but the SDK.
- `IntegrationTests` runs SQL Server in a container (Testcontainers), so Docker must be running; never point it at a local SQL Server. Only the OpenAPI snapshot test runs without Docker.
- `WinApp.Tests` is Windows-only and opens windows off screen.

CI runs all four in `.github/workflows/tests.yml`. Add `--coverage` to collect code coverage. A new SQL script or migration must also be added to the lists in `SqlServerFixture` and `MigrationTests`.

## Architecture

VocabularyTrainer is a modular monolith with a shared HTTP API. Every business operation must be available to clients without loading server assemblies. The API owns authorization, validation, normalization, review scheduling and persistence. Keep client presentation, session state and token storage separate.

```
WinApp → ApiClient → Api.Contract
                   → Client.Core → Common
Api → Api.Contract
    → Application → Domain → Common
    → DataAccess → Domain
    → Infrastructure → Domain
```

- **Domain** contains server entities, domain models, repository interfaces and service ports.
- **Application** implements the IApi*Service interfaces in Abstractions directly. Services own use cases and expected failures. Algorithms and authentication live in Services/Algorithms and Services/Auth. Keep this project independent of EF, DataAccess, HTTP and Api.Contract.
- **DataAccess** implements scoped repositories with one SQL Server EF context per request. Fluent configurations live in Configurations. Use the database project and manual migration scripts for schema changes.
- **Infrastructure** implements external ports such as IEmailSender. Future AI operations belong in Application with providers behind server-side ports here. Keep provider credentials, prompts, quotas and business rules out of clients.
- **Api** composes the server dependencies and hosts controllers, ApiMappings and BaseApiController. Take user IDs from CurrentUserId. Use /api/v1 for new clients and preserve legacy /api route aliases. Update openapi-v1.json with tools/generate-sdk.ps1 and follow tools/README.md for SDK generation and compatibility checks.
- **Api.Contract** holds wire DTOs and stable numeric enum values. Preserve backward compatibility with older installations.
- **Client.Core** owns client models, IWordsClient, IDictionariesClient, ITrainingClient, IAlgorithmCatalog and the stateful WordTrainerService. Do not reference server projects.
- **ApiClient** implements HTTP clients, IAccountClient, IAccountSettingsClient and AuthHeaderHandler. Register a separate session scope and isolated ITokenStore per user. Only the transport is shared. Never share a refresh token across users.
- **Desktop** is the Avalonia client. It runs on the API through ApiClient, one scope per account; sample data only on request. Details: [desktop.md](docs/assistant/desktop.md).
- **WinApp** uses MVP, folders by feature. Never hardcode UI text. Details: [winapp.md](docs/assistant/winapp.md).
- **Common** holds Result, Result<T>, ResultErrorKind, generic extensions, ErrorCodes (part of the wire contract) and ValidationLimits shared by server and client. Keep it independent of web and desktop concerns.
- **Database** mirrors SQL Server via SSDT. Write corresponding numbered scripts in VocabularyTrainer.Database/Migrations and apply them manually before deploying the matching API.

Each layer registers itself (`AddDataAccess`, `AddApplication`, `AddInfrastructure`, `AddApiClient`); the API context and repositories are scoped per request. A multi-user client host needs one scope and token store per account.

## Cross-cutting rules

- Never store secrets in the repository. Read the authentication reference when working with configuration or credentials.
- All endpoints require a bearer token by default; `AuthController` is anonymous. Controllers take user IDs only from `CurrentUserId`, never requests; contracts carry no `UserId`.
- Use `Result` for expected failures and throw unexpected errors. Preserve error kinds and codes across API and client boundaries.
- Nullable analysis is enabled in Api.Contract and Client.Core; `Directory.Build.props` keeps legacy projects disabled while they migrate.
