# Prompt for session B: pronunciation backend

Copy the whole text below into a new Codex session with a separate worktree from the current develop. The prompt is self-contained, even if this file is not yet in the base branch.

```text
You are agent B in VocabularyTrainer. Agent A is in parallel connecting Avalonia to the real API and fixing the client session. Your independent task is to research and implement the server basis of pronunciation of an existing word or expression and an HTTP client for future integration. Do not add buttons or a player to Desktop. Work to a checkable result, do not end with a comparison of providers.

Isolation: a separate git worktree from the current develop, branch feature/pronunciation-backend. If the session has already created a suitable worktree, use it. Do not work with A in one folder at the same time, do not switch the main working copy, do not delete taken branches or paths and do not overwrite others' changes.

Read AGENTS.md, docs/product.md, docs/assistant/csharp-conventions.md, docs/assistant/authentication.md, item 5 of specs/flashcards-stage-one.md, specs/flashcards-product.md and tools/README.md. If docs/workstreams/parallel-flashcards.md is available, read it. Do not repeat the research of the whole learning method. Before code write specs/pronunciation-backend.md with the chosen scope, wire contract, criteria and tests.

Product: first text cards with pronunciation on a button, then audio cards. What is needed now is voicing the studied word or expression in its language. It is not interface sound, a screen reader, pronunciation assessment or an audio question. WeightBased, SM-2, gestures and memory stay as they are.

Research realistic sources: local voices and server TTS or recordings. Check by official sources language coverage, pronunciation of words and expressions, ambiguity, response time, caching and licence terms and cost. With future server hosting in mind choose one justified option; do not build a universal media platform. Do not invent prices, availability or quality without checking. The interface language does not mean the language of the studied word.

Implement:
1. A use case in Application, a server-side port and a provider in Infrastructure according to the architecture. Provider credentials and rules are on the server; no client dependency on server assemblies.
2. An additional endpoint for pronouncing a saved word. The user is taken only from CurrentUserId; the server checks ownership and reads the current text and language itself. First describe the exact method and route, success format/MIME, errors, cancellation, timeouts and retry policy. Do not change existing DTOs of words, decks and reviews; support the mandatory legacy aliases by the project rules.
3. Reasonable reuse of the result by text, language or variant and voice or version where the source allows. Editing a word does not return the old pronunciation; a cache hit does not bypass authorization. Start without SQL schema changes; if that is really impossible, first justify a separate scope, do not create a migration along the way.
4. Distinguishable states: unsupported or unspecified language, missing configuration or availability, source error or timeout. Use Result and the accepted API error contract. Voicing creates no TrainingReview and does not change progress.
5. A new interface and models in a separate pronunciation area of Client.Core and a separate HTTP adapter of ApiClient. Opt-in registration in a NEW file using the existing scoped HttpClient; do not change the existing DependencyInjection.cs and auth mechanism. No own token store and no registration in Desktop.
6. Update OpenAPI/SDK/snapshots by tools/README.md, add meaningful tests of the use case, transport and endpoint and errors. Add new fields, enums and error codes compatibly, do not renumber existing ones.

Your files: pronunciation additions in Api/Api.Contract/Application/Domain/Infrastructure, new Client.Core pronunciation models and port and new ApiClient pronunciation files, needed server DI, OpenAPI/SDK and new pronunciation tests. Do not touch Desktop, the current ApiClient/Auth/AuthHeaderHandler/DependencyInjection, existing training and word DTOs and algorithms, DataAccess/Database, UI resources and the client session. These boundaries are more important than passing refactoring. Record a neighbouring defect you find separately.

Documents: keep specs/pronunciation-backend.md and docs/assistant/pronunciation.md. While A works, the shared docs/status.md, docs/decisions.md and specs/README.md belong to A. In the meantime you may have a draft PR with explicitly unfinished shared documentation. After A is merged, update your branch from develop with an ordinary merge without rewriting published history, then add your index line, the decision on the source and current links and status. Before that do not mark the PR Ready or the shared documentation finished. If A is not merged yet, do not wait for hours with a tool: hand over the finished independent implementation and an exact list of remaining integration actions. This is a temporary order, not a waiver of the documentation rules of AGENTS.md.

Do not take subscriptions, buy services or spend paid APIs without separate permission. If the needed access or key is missing, implement a checkable configuration adapter and tests, but mark the real voice and quality as unchecked; do not substitute success with fake audio and do not declare the endpoint checked on a real source. Do not print keys, tokens, user texts or secret configuration.

Checks: dotnet build src/server/VocabularyTrainer.Api; dotnet test --project tests/VocabularyTrainer.UnitTests; needed IntegrationTests only with SQL Server in Testcontainers; contract and SDK by tools/README.md. When running the API locally use your own port, do not change the shared IIS, SMTP, computer env, launchSettings or the local SQL database. Do not clean others' bin/obj, the NuGet cache or shared containers. Do not start unexpectedly loud sound and do not change system volume.

In the handoff: the chosen source with links and limits, a matrix of really supported and checked languages, the exact HTTP contract and errors, configuration names without secret values, MIME, limits, cancellation and retry, cache and word editing, opt-in client registration, tests and what is unchecked. Connecting a speaker or player to the real Desktop is done by a separate following task after A and B are merged. Your PR alone does not close user pronunciation or the whole stage 1.

After the checks make a commit, push your branch and open a separate PR into develop. This is part of the assignment. While the shared documentation and the integration after A are not finished, leave it draft and state what remains. Do not merge yourself and do not force-push others' branches.
```
