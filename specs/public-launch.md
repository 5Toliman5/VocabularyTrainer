# Public launch 1.0 with a server on the internet

**Status:** draft; stages 1–3 done

**Updated:** 2026-12-29

## Problem and goal

Version 1.0 is meant for outside people (the user's decision). Now the client talks to `http://localhost:8080`, so it cannot be used without one's own server, SQL Server and SMTP. Goal: a person downloads the application, installs it without administrator rights, registers by e-mail and studies. Data is stored on our server.

What the code has now:

- `deploy-api.ps1` deploys the API only to local IIS, over HTTP, in the `Development` environment.
- SMTP is configured for a local Mailpit by default.
- Migrations are applied by hand.
- The Silero voices for ru and de are allowed for non-commercial use only ([pronunciation](pronunciation-backend.md)).

## Scope and decisions

- In scope: hosting the API and database, HTTPS, mail, backups, account deletion, privacy policy, client installer and updates.
- Out of scope: synchronization, payment, Telegram bot, mobile clients, import and export. Local mode already exists and is described [separately](offline-mode.md).
- Hosting proposal (not confirmed): one Linux VPS in the EU with the API, SQL Server Express and a reverse proxy with an automatic certificate in Docker. Reasons: no Windows licence fee, integration tests already run on SQL Server under Linux. Alternative: a Windows VPS with IIS, then `deploy-api.ps1` changes less.
- Open questions for the owner:
  - where to rent the server and the monthly budget;
  - the domain name;
  - the mail sending service;
  - whether Russia is among the launch countries: requirements to store its citizens' data may need a separate decision;
  - in whose name the privacy policy is published and what contact it gives;
  - whether to sign the installer with a certificate (without a signature Windows shows a warning).

Client items (AC8–AC10, stage 3) concern Avalonia Desktop: WinForms is frozen and works only locally (see `docs/decisions.md`).

## Scenarios and acceptance criteria

- [ ] AC1. The API is available over HTTPS on its own domain; an HTTP request is redirected.
- [x] AC2. In production Swagger is unavailable and errors reveal no internal details.
- [x] AC3. Rate limiting counts the client's address, not the proxy's.
- [ ] AC4. The registration and password reset code arrives in an ordinary mailbox.
- [ ] AC5. The database is copied daily off the server; restore from a copy is checked.
- [x] AC6. The user deletes the account from the application; their decks, words, history and sessions are deleted, others' data is unchanged.
- [ ] AC7. The privacy policy is available by a link at registration and in "Account".
- [ ] AC8. The installer installs the application on a clean Windows without .NET and administrator rights; the client uses the public address by default.
- [x] AC9. Logs and settings are written to `%LOCALAPPDATA%`; the version is visible in the application.
- [ ] AC10. The client reports a new version; an old client keeps working with a new API.
- [ ] AC11. A release is repeated by an instruction: database copy, migrations, API, health check, rollback.

## Implementation plan

Stages go in order; the first two do not depend on the hosting choice.

1. **API ready for the internet:** `Production` environment, Swagger only in development, proxy headers, health check (AC2, AC3). **Done 2026-12-29:**
   - Swagger and `swagger.json` are served only in `Development`;
   - `X-Forwarded-For` and `X-Forwarded-Proto` are accepted only from loopback and the addresses or networks in `ReverseProxy:TrustedProxies` (on the server: `ReverseProxy__TrustedProxies__0`), one hop; an invalid value stops start-up;
   - `GET /health` without sign-in: `Healthy` (200) or `Unhealthy` (503) by database availability; migrations are not checked;
   - `deploy-api.ps1` still deploys local IIS in `Development`. `Production`, HTTPS and restricting `AllowedHosts` are stage 4.
2. **Account:** `DELETE /api/v1/me` confirmed by password or code, deletion in one transaction, a button in "Account" (AC6). **Done 2026-12-29:**
   - confirmation by password or a code from e-mail (`POST /api/v1/me/deletion-code`, the code is bound to the account); both requests are under the sign-in rate limit, a wrong confirmation is 400, not 401;
   - deletion is immediate and irreversible, in one transaction: words, decks, history, sessions, sign-in methods and their codes; shared pronunciation audio stays; no migration needed;
   - Desktop has a "Delete account" card with a second question; local mode has no account.
3. **Client:** version, paths in `%LOCALAPPDATA%`, installer, update check (AC8–AC10). **Own installer done 2026-12-29:**
   - at launch to production the main channel will be Microsoft Store (MSIX packaging is separate work; note that removing MSIX usually erases AppData, where the local database is); the own unsigned installer is the fallback;
   - `tools/desktop-installer/build.ps1` builds a self-contained `Setup.exe` (Velopack, about 170 MB) and update files; installation into the user profile without administrator rights;
   - an installed copy looks for a new version in `UpdateSource` (GitHub Releases) at start, downloads, reports and installs after closing; without network or a release it keeps working and logs the error;
   - the public API address is not chosen yet: `http://localhost:8080` by default, another is set with `-ApiUrl`;
   - no releases were published on GitHub.
4. **Server:** containers, secrets in environment variables, certificate, migrations, backups, release instruction (AC1, AC5, AC11).
5. **Mail and texts:** sending service, domain records, privacy policy (AC4, AC7).
6. **Trial run** for a few people, then 1.0.

- API and compatibility: additions to `/api/v1` only, update `openapi-v1.json`.
- Data: account deletion relies on the deletion order in the repository; if a cascade is needed, a separate migration.
- Security: secrets do not get into the repository; SQL Server is not open to the internet.

## Verification of the result

| Criterion | Check | Result |
| --- | --- | --- |
| AC4 | Requesting a reset code through the local API | Partly, 2026-12-29: a letter through a personal Gmail arrived in the Inbox of a Gmail mailbox; a sending service, own domain and other mailboxes not checked |
| AC2, AC3 | Unit and integration tests | Passed 2026-12-29: 417 and 119 tests; not checked behind a real reverse proxy |
| AC6 | `IntegrationTests/AccountDeletionTests`, `Desktop.Tests/AccountDeletionTests` | Passed 2026-12-29 on SQL Server in Testcontainers and client test data; also then on the local API and a real database: registration, refusal with a wrong password, deletion by password and by code through Desktop screens without a window, letters caught by a local trap; not checked in a visible window or on the deployed IIS |
| AC8 | Silent install and uninstall on the developer machine | Partly, 2026-12-29: without administrator rights, shortcuts created and removed, user data unchanged; a clean Windows without .NET and a public address not checked |
| AC9 | Path code, already in effect | Settings, session and logs in `%LOCALAPPDATA%`, version on the "Account" page |
| AC10 | An installed 0.9.0 updated to 0.9.1 from a local folder (off-screen window, temporary check insert) | Passed 2026-12-29; from GitHub Releases and the visible new-version message not checked; compatibility of an old client with a new API is covered by contract tests |
| AC1, AC4, AC5, AC7, AC8, AC11 | Manual check on a server and a clean Windows | Not done |
