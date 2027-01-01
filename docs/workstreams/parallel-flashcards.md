# Two independent streams of the first stage

Updated: 2026-12-29. Both streams are done and merged; the document and the two prompts are kept as history.

## Split

| Stream | Result | Self-contained prompt |
| --- | --- | --- |
| A: Avalonia and the real API | Session, protected storage of the refresh token, real cards and progress, restore after restart | [Agent A](agent-a-desktop-api.md) |
| B: pronunciation server | A researched source, a working server ability to voice one's own word and a client HTTP adapter without UI | [Agent B](agent-b-pronunciation.md) |

Stream A corresponds to item 1 and the limited check of item 2 of the [stage plan](../../specs/flashcards-stage-one.md). Stream B does the research and server part of item 5 in advance. It does not change the order of product stages: audio cards remain the second stage.

This split is preferable to developing connection, gestures and learning targets at once: the latter touch shared models, history and training UI. No agent is now assigned a new scheduler, a learning target migration or a change of answer grading.

## Session isolation

**Two separate git worktrees** are needed, not two branches in one folder. Current branch, index, sources, `bin/obj`, test reports and build configuration are each session's own. History and refs stay shared between worktrees, so one must not force-push another's branch, switch the main working copy or change the shared git config.

In every new session choose Worktree mode and the current `develop` as base. Branch names: `feature/desktop-api-session` and `feature/pronunciation-backend`. If a worktree is created by hand, first check the name and path are free. Do not delete existing working copies because of a name clash. Reuse the current session's worktree if it is suitable.

Every agent reads only the needed AGENTS.md links and its task; a full repeat of the learning research is not needed. If these preparatory documents are not yet committed to the base, the prompt copied whole is self-contained. Do not copy the main session's whole uncommitted working tree into new branches.

## Code ownership

| Area | A | B |
| --- | --- | --- |
| Desktop: Program, AppServices, AppRoot, authorization, settings, resources, project | Changes for the real connection | Does not change |
| Desktop: training table, gestures, grading model, visual design | Keeps behaviour; only a pointwise necessary integration edit | Does not change |
| ApiClient: existing Auth/, AuthHeaderHandler, DependencyInjection | Changes if needed, keeping current contracts | Does not change |
| ApiClient: new pronunciation files | Does not create or connect | New HTTP client and a separate opt-in registration extension; does not edit the existing AddApiClient |
| Client.Core | Existing interfaces and training: read only | Only new pronunciation interface and models in a separate namespace; does not change existing models |
| Api, Api.Contract, Application, Domain, Infrastructure | Read only | Additions for pronunciation; no rework of auth, review or algorithms |
| DataAccess, Database, SQL migrations | Does not change | Does not change in the first iteration; a new schema needs a separate justification and an agreed boundary |
| Tests | Desktop.Tests and the existing auth part of UnitTests | New pronunciation tests in UnitTests and IntegrationTests; does not change current auth tests and Desktop.Tests |

If a boundary must be crossed, first describe the concrete blocker in one's own specification. An isolated local alternative is preferable to automatically editing others' files. A neighbouring defect outside the task is passed on as a separate finding; do not fix it along the way.

## Joining

A registers and consumes no pronunciation; B adds no speaker, player or UI settings to Desktop. So they do not wait for each other's future contract.

B fixes the new wire contract in its specification before implementation: method and route, success format, MIME, errors, supported languages, cancellation and timeouts, retry and cache policy. It takes the user from CurrentUserId, checks word ownership and reads text and language on the server. Current DTOs of words, decks and review stay compatible. New voicing writes no TrainingReview and does not change memory.

B's new ApiClient adapter may have a separate opt-in registration method taking the already registered scoped HttpClient. B creates no second token mechanism. This is the integration boundary, not an instruction to use a particular TTS provider or an already chosen route.

In the handoff B must describe how a future Desktop uses the contract. Provider credentials, paid capabilities and a real voice check have a separate status: a test with substituted HTTP is not passed off as checked real sound.

## Documentation and PRs

Before code A creates `specs/desktop-api-session.md`, B creates `specs/pronunciation-backend.md`. Each updates its specification and the reference relating to its work; these changes satisfy the documentation requirement in CI.

While both write code, A owns the shared `docs/status.md`, `docs/decisions.md`, `specs/README.md` and marks only its own progress; B records its decisions and results in its own specification and the new `docs/assistant/pronunciation.md`. For complete final documentation B updates the shared files **after A is merged and its own branch updated**. This is the order of completion, not a permanent exception from AGENTS.md.

B may create a draft PR early with explicitly unfinished shared documentation. Before Ready its index line, the record of the accepted source decision and a current status must exist. If A is not merged yet, B finishes the independent implementation and hands it over as ready for integration; it does not block its session for hours with a waiting tool and does not falsely mark acceptance or the PR ready. B may be merged before A only after the coordinator explicitly redistributes the shared files.

The prompts explicitly assign branch, implementation, commit, push and a separate PR into develop; the permission is received by the agent of the session the owner sends the prompt to. Merging on one's own is not assigned. Two tasks are two PRs, not one mixed; the current preparation of documents is not published automatically.

## Integration order and next step

1. A passes its own acceptance and merges into develop.
2. B updates its branch from develop with an ordinary merge without rewriting published history, checks compatibility with the scoped HttpClient, updates the shared documents and passes final checks. Then B merges.
3. A new following task, in session A or a separate one: speaker and player in training and word details, opt-in registration of the pronunciation client, loading, error and stop states, cancelling the old sound on card change, localization and joint acceptance with the real API. Only here one owner changes AppServices and UI for audio.

The third task is mandatory to complete user pronunciation. The first two PRs alone do not close the "text cards and pronunciation" stage. The gradual iterations of grading, targets and FSRS provided by the plan are still needed.

## Shared computer resources

- Build and run tests only from one's own worktree. Do not clean others' `bin/obj`, NuGet cache or the shared build server because of one's own build error.
- Do not apply migrations, deploy-api.ps1, IIS changes, the Docker daemon or SMTP configuration. A may do the allowed manual pass through the existing dev API; use one's own synthetic data and delete only test records it explicitly created.
- When running the API locally B uses a separate port through a launch override and does not rewrite the shared launchSettings or computer env. IntegrationTests use Testcontainers and their own containers, not the local SQL Server.
- For long GPU or visible-window measurements agree a slot with the owner beforehand; do not measure smoothness and load the GPU at once. Source isolation does not isolate the screen, audio output and system load.
- Do not change system time, volume or output device, do not play audio unexpectedly in the background. Mark network and external calls apart from fully local tests.

## Check of the preparation

This is documentary preparation, not a completed implementation. Four existing DocumentationTests passed by running the built test exe directly; 32 local links in five affected documents and `git diff --check` were also checked. The status size is 2,904 characters with a limit of 3,000. Functional criteria of the tasks are not closed here.
