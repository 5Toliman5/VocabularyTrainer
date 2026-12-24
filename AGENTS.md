# AGENTS.md

Shared instructions for AI coding assistants. Read the relevant reference before changing its area:

- [Authentication and secrets](docs/assistant/authentication.md): sign-in, sessions, credentials, codes and secret configuration.
- [Words, dictionaries and training](docs/assistant/training.md): editing invariants, review transactions, algorithms and training scope.
- [Database](docs/assistant/database.md): schema and migrations.
- [C# conventions and error handling](docs/assistant/csharp-conventions.md): read before editing C#; applies solution-wide.

Read only relevant files and targeted search results; avoid loading generated artifacts or the whole repository unless the task requires it.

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
```

- `UnitTests` needs nothing but the SDK.
- `IntegrationTests` runs SQL Server in a container (Testcontainers), so Docker must be running; never point it at a local SQL Server. Only the OpenAPI snapshot test runs without Docker.
- `WinApp.Tests` is Windows-only and opens windows off screen.

CI runs all three in `.github/workflows/tests.yml`. Add `--coverage` to collect code coverage. A new SQL script or migration must also be added to the lists in `SqlServerFixture` and `MigrationTests`.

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
- **WinApp** uses MVP. Program.SignIn restores a session via DpapiTokenStore or shows LoginForm. Folders are by feature and namespaces follow them: Features/<name> keeps a tab with its view interface, presenter and dialogs; Features/Shell holds MainForm and what all tabs share; AppStart, Styling, Shared and Preferences are cross-cutting. Each tab is a passive UserControl; MainForm is only the shell (navigation, shared deck colors, dialogs, busy state). Page presenters run user actions through ViewActionRunner and share decks through DeckCatalog; they do not reference each other. Per-algorithm texts and labels live in Shared/AlgorithmPresentation. Never hardcode UI text: add a property to Shared/Constants.cs and its value to every Resources/Strings*.resx (en-US neutral, ru, de); Application and ApiClient texts live in their own Resources/Messages*.resx. Use Shared/Constants.cs for new strings and set hover hints where the control is created, in sync with behaviour.
- **Common** holds Result, Result<T>, ResultErrorKind, generic extensions, ErrorCodes (part of the wire contract) and ValidationLimits shared by server and client. Keep it independent of web and desktop concerns.
- **Database** mirrors SQL Server via SSDT. Write corresponding numbered scripts in VocabularyTrainer.Database/Migrations and apply them manually before deploying the matching API.

### Dependency injection

- `DataAccess.AddDataAccess(connectionString)` — registers scoped `VocabularyTrainerDbContext`, scoped `IVocabularyTrainerDbContext` (same instance per request), and **scoped** repositories.
- Application.AddApplication() registers scoped application services, algorithms and authentication. The API host calls AddDataAccess, AddApplication, AddInfrastructure and AddApiAuthentication independently.
- ApiClient.AddApiClient(baseUrl, clientType) registers scoped clients and WordTrainerService. WinApp creates one scope for the signed-in session. A multi-user host creates separate scopes and supplies token storage isolated per account.

## Cross-cutting rules

- Never store secrets in the repository. Read the authentication reference when working with configuration or credentials.
- All endpoints require a bearer token by default; `AuthController` is anonymous. Controllers take user IDs only from `CurrentUserId`, never requests; contracts carry no `UserId`.
- Use `Result` for expected failures and throw unexpected errors. Preserve error kinds and codes across API and client boundaries.
- Nullable analysis is enabled in Api.Contract and Client.Core; `Directory.Build.props` keeps legacy projects disabled while they migrate.
