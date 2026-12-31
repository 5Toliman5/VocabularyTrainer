# Authentication and secrets

### Secrets

Secrets are **never** stored in `appsettings.json` or anywhere in the repository. The API reads them from configuration keys that come from:

- **Development:** .NET user-secrets of `src/server/VocabularyTrainer.Api` (`UserSecretsId` in the `.csproj`; loaded automatically when `ASPNETCORE_ENVIRONMENT=Development`, which `launchSettings.json` sets).
- **IIS / servers:** environment variables (`Section__Key`). `deploy-api.ps1` copies every user-secret of the deploying Windows user into environment variables of the IIS application pool (stored in `applicationHost.config`, readable only by Administrators/SYSTEM); the app pool identity cannot read the developer's user-secrets itself.

| Key | Required | Purpose |
| --- | --- | --- |
| `ConnectionStrings:Default` | yes | SQL Server connection string |
| `Jwt:SigningKey` | yes | HMAC key for access tokens, ≥ 32 bytes |
| `Smtp:UserName`, `Smtp:Password` | for a real SMTP relay | not needed for Mailpit |

```bash
dotnet user-secrets set "ConnectionStrings:Default" "Server=...;Database=VocabularyTrainer;..." --project src/server/VocabularyTrainer.Api
dotnet user-secrets list --project src/server/VocabularyTrainer.Api
```

The API fails fast at startup with an explicit message when a required secret is missing. Changing `Jwt:SigningKey` invalidates issued access tokens only; clients renew them transparently with their refresh tokens.

## Authentication

One **account** (`Users`) per person, many **identities** (`UserIdentities`: unique `(Provider, ProviderKey)`) — the ways to sign in. Provider codes live in `IdentityProviders` (`email`, `phone`, `telegram`, `google`, `apple`, `facebook`). `ProviderKey` is canonical: lower-cased email, E.164 phone, or the provider's stable user id (never an email for external providers). The password belongs to the account (`Users.PasswordHash`, nullable) and works with any email/phone identity of that account.

Every sign-in path ends in `AuthService.IssueTokensAsync`: the API issues its **own** short-lived JWT access token (`sub` = user id, 15 min, `Jwt` config section) plus an opaque refresh token (60 days, stored only as SHA-256 in `RefreshTokens`). Refresh **rotates** the token; presenting an already-rotated token revokes all of the user's sessions (theft detection). Password reset also revokes all sessions.

Each access token also carries a signed `sid` identifying its active refresh-token row. JWT validation checks the session and account in SQL on each authenticated request. During an upgrade, clients can refresh older tokens without this claim. Password changes retain only the session identified by the validated token. Both password replacement and revocation commit in one transaction.

The Avalonia client holds a per-file lock across loading, rotating and saving its DPAPI token, one file per server address. Local-only WinForms 1.0.0 has no sign-in ([local mode](../../specs/offline-mode.md)). Temporary network failures during restore allow retry. A rejected refresh clears the matching saved session. A running client must never retry a request under another account when the stored token changes.

One-time codes (`VerificationCodes`, SHA-256 bound to channel/target/purpose) confirm ownership of an email before registration, password reset, or linking. Link codes also include the requesting user ID in the hash. The server reserves a code under a database lock before sending it, then releases the lock before SMTP delivery. Limits (TTL, resend cooldown, per-hour cap, max attempts) come from the `Auth` config section. The credential endpoints (codes, register, login, external, password reset) are also rate-limited per IP; refresh and logout are not, because server-side clients and NAT-ed users share one IP. Codes and refresh tokens are purged one day after they expire by `AuthCleanupHostedService` (API host, every 6 h) via `IAuthMaintenanceService`.

**API rules.** All endpoints require a bearer token (global fallback policy); `AuthController` is `[AllowAnonymous]`. Controllers take the user id **only** from `BaseApiController.CurrentUserId` (the `sub` claim) — never from the request. Contracts carry no `UserId`. Domain services keep their `int userId` parameters.

**Extending.**
- New code delivery channel (Telegram/Viber for phone numbers, SMS): implement `IVerificationCodeSender` with `Channel = IdentityProviders.Phone` and register it. Phone normalization lives in `LoginNormalizer`.
- New sign-in provider (Telegram, Google, Apple, Facebook): implement `IExternalAuthProvider` (validate the provider credential → `ExternalIdentity`) and register it; `POST api/auth/external/{provider}` then signs in or creates the account.
- New client: send a distinct `ClientInfo.ClientType` (e.g. `"Telegram"`); store the refresh token securely on that platform.

Accounts are never merged automatically by matching email. Linking an identity to an existing account goes through `api/me/identities` (with a code) and fails with 409 if the identity belongs to another account.

## Behind a reverse proxy

The per-address limit on auth requests counts the address from `X-Forwarded-For` only when the request comes from loopback or from `ReverseProxy:TrustedProxies` (addresses or networks); set it wherever a proxy runs on another address, or all clients share one limit ([ReverseProxy.cs](../../src/server/VocabularyTrainer.Api/Infrastructure/ReverseProxy.cs)). `GET /health` is anonymous and reports whether the database answers. Swagger is served only in `Development`.

## Deleting an account

`DELETE /api/v1/me` takes the password or a code from `POST /api/v1/me/deletion-code`; both are rate limited, and a wrong confirmation is 400 so that the client keeps its session. `IUserRepository.DeleteAsync` removes everything in one transaction. **A new table holding a user's data must be added there** unless it cascades from the user or from a word. Shared pronunciation audio stays.

## One session in several processes

Processes of one user (the app and its `--remind` wake-up) share the token file: when another one rotated the token, `AccountClient` continues with the stored one if it names the same user.
