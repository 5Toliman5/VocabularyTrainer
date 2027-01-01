# Shared API and the first WinForms client

**Status:** implemented. Independent acceptance was done on 2026-12-21, all P0 scenarios passed. Remarks on AC12 remain.

**Updated:** 2026-12-21. Comparison base: `e945f52`, including new files on top of that commit.

[Manual acceptance plan and report form](api-winforms-test-plan.md)

## Problem and goal

Earlier WinForms used a business layer shared with the server, and HTTP adapters imitated repositories. A new client had to understand server details. The goal of the changes is to give any client the full cycle from registration to word review over HTTP. The server checks rights, input and grades uniformly. The client is responsible for the interface, the current training and storing its session.

## Scope and decisions

The scope includes all functional changes of the API, data schema, client libraries and WinForms relative to the base. New platforms, AI, connection of real external providers, automated tests and IIS deployment are postponed. Changes to agent instructions are not product features.

### Implementation plan and compatibility

1. Separate the server [Application](../src/server/VocabularyTrainer.Application/) from the client [Client.Core](../src/clients/shared/VocabularyTrainer.Client.Core/) and [ApiClient](../src/clients/shared/VocabularyTrainer.ApiClient/). Application reaches Domain through interfaces. WinForms works through client libraries. Within one process every account needs its own scope and token store.
2. Keep the old `/api` routes next to `/api/v1`. Publish only v1 in [OpenAPI](../openapi-v1.json). Keep numeric enum values. Turn expected errors into ProblemDetails with a machine field `code`. Clients take the HTTP status into account for an unknown code.
3. Before starting the new API on an existing database apply [004_training_reviews.sql](../src/server/VocabularyTrainer.Database/Migrations/004_training_reviews.sql). The owner reported that the migration is applied. It adds answer history without reconstructing old answers. A new database uses the current SSDT schema. Algorithm state and the history record change in one transaction in [TrainingReviewRepository](../src/server/VocabularyTrainer.DataAccess/Repositories/TrainingReviewRepository.cs).
4. Check the signed `sub` and `sid` on every authorized request. An extra SQL read lets a revoked session be rejected at once. An old JWT without `sid` needs a refresh through a valid refresh token. Linking an address after the update needs a new code if the former one was issued without binding to the user. Configuration and secrets are described in the [reference](../docs/assistant/authentication.md).
5. Move WinForms to PerMonitorV2, adaptive layout and scrolling. Align the state of the sign-in form, word editor, training and account with the result of the server operation.

## Scenarios and acceptance criteria

The numbers on the right lead to check groups in the plan. A criterion is closed after an independent run of all related cases.

| ID | Observable result | Checks |
| --- | --- | --- |
| AC01 | Both builds pass. The client loads no server assemblies. The contract export is reproducible, the SDK is generated, old routes keep their behaviour. | B01–B03 |
| AC02 | Only the owner sees and changes their data. Substituting parameters does not change the user. A refusal reveals no others' resources or secrets. | B04, A01, D04 |
| AC03 | Registration, sign-in, password recovery and address linking check purpose, lifetime and single use of a code. Limits withstand concurrency. A delivery error spends no quota. | A02–A06 |
| AC04 | Profile and sign-in methods agree between clients. The last sign-in method cannot be removed and another's address cannot be taken. The password changes atomically with revoking other sessions. | A07–A09 |
| AC05 | Rotation replaces the token pair. Reusing an old refresh after a finished rotation revokes all account sessions. Sign-out, password reset and blocking act on the very next request. | S01–S04 |
| AC06 | WinForms restores the session through DPAPI. A connection failure allows a retry. A rejected refresh ends the session. Retry after 401 is limited to one attempt and keeps the request body. Another account never receives a deferred operation. | S05–S10 |
| AC07 | Decks support create, change and delete. The language changes with the language of the words. The last deck is protected even under competing deletes. | D01–D04 |
| AC08 | The server checks the normalized word and translations. The page shows the main translation. Filters, sorting, counters and paging agree with the content. | W01–W03 |
| AC09 | Editing replaces the full set of entries, keeping ID, history and progress. A stale version is rejected. Deleting a word clears dependent data. | W04–W06 |
| AC10 | Selection takes deck, due time and limit into account. Every card reports the algorithm and available grades. Switching the algorithm keeps former progress. | T01–T04 |
| AC11 | One answer with one UUID changes progress once, including a retry after a lost response. A conflicting repeat is rejected. Without a UUID every request is a separate answer. | T05–T08 |
| AC12 | The main operations are available through the WinForms UI. Forms keep input on DPI change, controls are readable and reachable at all four scales. | U01–U04 |

## Verification before independent acceptance

| Criteria | Confirmed in the previous run | Remainder |
| --- | --- | --- |
| AC01 | `dotnet build src/server/VocabularyTrainer.Api -c Release --no-restore` and a similar WinForms build passed without errors or warnings. The export matched the JSON. | Independent comparison of SDK, dependencies and routes |
| AC02–AC06 | Isolated SQL LocalDB and SMTP, API requests, separate client processes with DPAPI. Checked the main scenarios of registration, linking, revocation, blocking, password reset, token reuse, API unavailability, a damaged file and six parallel requests after a key change. | Check the whole matrix, including delivery failures and competition of two instances |
| AC07–AC11 | This document has no full protocol on data and training. | Run D, W and T with database checks |
| AC12 | 10 states rendered at each of four DPIs with programmatic switching. | Interactive run and moving between physical monitors |

Earlier observations do not count as results of a new run. Keep a separate status for every case in the report.

## Result of independent acceptance of 2026-12-21

| Priority | PASS | FAIL | BLOCKED |
| --- | ---: | ---: | ---: |
| P0 | 30 | 0 | 0 |
| P1 | 13 | 1 | 1 |

AC01–AC11 are confirmed on an isolated LocalDB stand with a local SMTP, through HTTP, the real ApiClient and WinForms forms. Both Release builds passed without errors or warnings, the OpenAPI export matched the snapshot.

AC12 is confirmed partly. U01 and U02 passed. Checking U03 found that long phrases are cut on the training tab (FAIL). U04 succeeded with DPI emulation, but the physical move between monitors is blocked by the lack of a second monitor. Both items are recorded in [technical debt](../docs/technical-debt.md).

On 2026-12-22 the display of long phrases in training was fixed. Checks of the fields and button availability under emulation of four scales succeeded. Details and remaining checks are in [technical debt](../docs/technical-debt.md).
