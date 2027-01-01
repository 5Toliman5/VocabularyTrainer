# AGENTS.md

Shared instructions for AI coding assistants. VocabularyTrainer is a vocabulary flashcard app: REST API, SQL Server, Windows clients.

## Where to look

Open only what the task needs:

| Question | Read |
| --- | --- |
| Where code goes, how to extend (read before adding a type, tab, theme, algorithm) | [docs/assistant/architecture.md](docs/assistant/architecture.md) |
| Where are we, what is next, what is unverified | [docs/status.md](docs/status.md) |
| Why something is the way it is | [docs/decisions.md](docs/decisions.md) |
| WinForms client: screens, training table, hotkeys, checking UI | [docs/assistant/winforms.md](docs/assistant/winforms.md) |
| Avalonia client: run, session, test, measure | [docs/assistant/desktop.md](docs/assistant/desktop.md) |
| Words, decks, review transactions, algorithms, undo | [docs/assistant/training.md](docs/assistant/training.md) |
| Sign-in, sessions, codes, secrets | [docs/assistant/authentication.md](docs/assistant/authentication.md) |
| Schema and migrations | [docs/assistant/database.md](docs/assistant/database.md) |
| Editing C# (read first), error handling | [docs/assistant/csharp-conventions.md](docs/assistant/csharp-conventions.md) |
| A feature's scope, criteria and check results | index in [specs/README.md](specs/README.md) |
| API contract, SDK, compatibility | [tools/README.md](tools/README.md) |

Search tracked files before reading: `bin`, `obj` and `openapi-v1.json` are large and generated.

## Documentation is part of the work

Update what your change made outdated:

- how something works → the reference for that area in `docs/assistant/`;
- a choice between alternatives → one row in `docs/decisions.md`;
- progress, next steps, unchecked items → `docs/status.md` (replace lines, do not append a log);
- non-trivial behaviour → its specification, and its row in the index.

Keep it cheap to read: one fact in one place and links elsewhere; record why and the non-obvious, not what the code already says. Unit tests check links, the spec index and the size of this file and of the status. CI fails a pull request that changes code and no documentation; when none is needed, its description needs a line `Docs: not needed - <reason>`.

## Git

Branch `feature/*` from `develop` and open pull requests into `develop`, never `master`. Commit and push only when asked. Releases are tags (`v0.9.0`). Documentation, commit messages and PR descriptions are in English.

## Specification-driven development

For non-trivial behavior changes, follow [specs/README.md](specs/README.md): write or update a focused specification before implementation, then keep it aligned with the outcome. Small fixes and documentation-only changes do not require a new specification. The user's requested scope and decisions take precedence.

## Build & Run

```bash
# Build projects (not the SSDT solution)
dotnet build src/server/VocabularyTrainer.Api
dotnet build src/clients/windows/VocabularyTrainer.WinForms -c Release

# Run the REST API (port 8080 by default in IIS; dev port depends on launchSettings.json)
dotnet run --project src/server/VocabularyTrainer.Api

# Run the WinForms desktop app
dotnet run --project src/clients/windows/VocabularyTrainer.WinForms

# Deploy API to local IIS
powershell -File deploy-api.ps1
```

Rebuild WinForms in Release after changes. For Desktop and API changes, follow the owner's [local workflow](docs/assistant/desktop.md).

Tests use xUnit v3 on Microsoft.Testing.Platform (opted in by `global.json`) and live in `tests/`:

```powershell
dotnet test --project tests/VocabularyTrainer.UnitTests
dotnet test --project tests/VocabularyTrainer.IntegrationTests
dotnet test --project tests/VocabularyTrainer.LocalTests
dotnet test --project tests/VocabularyTrainer.WinForms.Tests
dotnet test --project tests/VocabularyTrainer.Desktop.Tests
```

- `UnitTests` and `LocalTests` (SQLite) need nothing but the SDK.
- `IntegrationTests` runs SQL Server in a container (Testcontainers), so Docker must be running; never point it at a local SQL Server. Only the OpenAPI snapshot test runs without Docker.
- `WinForms.Tests` is Windows-only and opens windows off screen.

CI runs all five in `.github/workflows/tests.yml`. Add `--coverage` to collect code coverage. A new SQL script or migration must also be added to the lists in `SqlServerFixture` and `MigrationTests`; an EF model change needs a SQLite migration too.

## Architecture

VocabularyTrainer is a modular monolith with a shared HTTP API. Clients reach every business operation without loading server assemblies (local mode excepted). The API owns authorization, validation, normalization, review scheduling and persistence. Keep client presentation, session state and token storage separate.

```
src/server          Api → Application, DataAccess.SqlServer → DataAccess, Infrastructure → Domain → Common; Api → Api.Contract
src/clients/shared  ApiClient → Client.Core → Common; ApiClient → Api.Contract; Client.Local → Client.Core, Application, DataAccess.Sqlite
src/clients/app     Ui → Presentation → ApiClient; SampleData → Presentation
src/clients/windows Desktop → Ui; WinForms (frozen) → Client.Local
```

Follow SOLID: a new theme, tab or algorithm is a new entry, not an edit of what uses it. A deliberate departure goes to [architecture-exceptions.md](docs/assistant/architecture-exceptions.md) in the same change; architecture tests check references, platform independence and long files.

- **Domain**: server entities, domain models, repository interfaces and service ports.
- **Application** implements the IApi*Service interfaces: use cases and expected failures, algorithms, authentication. Independent of EF, DataAccess, HTTP and Api.Contract.
- **DataAccess**: EF model and scoped repositories that do not know the database. **DataAccess.SqlServer** adds the provider, one context per request, and everything written in T-SQL; **DataAccess.Sqlite** serves the local mode.
- **Infrastructure** implements external ports such as IEmailSender. AI providers belong here behind server ports; their credentials, prompts, quotas and rules stay out of clients.
- **Api** composes the server. Use /api/v1 and keep legacy /api aliases. Update openapi-v1.json with tools/generate-sdk.ps1 and follow tools/README.md.
- **Api.Contract** holds wire DTOs and stable numeric enum values. Preserve backward compatibility with older installations.
- **Client.Core**: client models, client interfaces and the stateful WordTrainerService. No server projects.
- **ApiClient**: HTTP clients. One session scope and ITokenStore per user; never share a refresh token across users.
- **Client.Local**: the same interfaces over a local database.
- **Presentation, Ui, SampleData** are the app on any platform; **Desktop** is its Windows head, one session scope per account. Presentation uses client contracts, not HTTP. Details: [desktop.md](docs/assistant/desktop.md).
- **WinForms** is frozen, local only. MVP, folders by feature. Never hardcode UI text. Details: [winforms.md](docs/assistant/winforms.md).
- **Common**: Result types, ErrorCodes (part of the wire contract) and ValidationLimits for server and client.
- **Database** is SSDT. Add numbered scripts in src/server/VocabularyTrainer.Database/Migrations and apply them before deploying the API.

Each layer registers itself (`AddSqlServerDataAccess`, `AddApiClient` and so on).

## Cross-cutting rules

- Never store secrets in the repository. Read the authentication reference when working with configuration or credentials.
- All endpoints require a bearer token by default; `AuthController` is anonymous. Controllers take user IDs only from `CurrentUserId`, never requests; contracts carry no `UserId`.
- Use `Result` for expected failures and throw unexpected errors. Preserve error kinds and codes across API and client boundaries.
- Nullable analysis is enabled in Api.Contract and Client.Core; `Directory.Build.props` keeps legacy projects disabled while they migrate.
