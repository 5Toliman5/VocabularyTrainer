# Specifications

For noticeable behaviour changes, first record what problem we solve and how to check the result, then implement. This is a working tool of a personal project: no task numbers or mandatory approvals. Branch rules are in `AGENTS.md`.

## When to create

Create or update a specification for a new capability or a significant behaviour change, especially if it touches several layers, the API, data or security. Small fixes, refactoring without behaviour change and documentation can do without one. If the work changes already described behaviour, update the corresponding specification; create a new one for a standalone capability.

## How to work

1. Find an existing specification on the topic. If needed create `specs/<clear-name>.md` from the [template](template.md); use a short hyphenated name in Latin letters.
2. From the code and the request describe current behaviour, goal, scope and checkable acceptance criteria. Do not present assumptions as facts. State assumptions for ambiguous decisions; ask the user only if a decision materially affects the result and cannot reasonably be taken on one's own.
3. Before implementing write a minimal technical plan and how each criterion is checked. For a simple change short items in the same file are enough. A specification needs no separate confirmation if the user has already assigned the implementation.
4. Implement, comparing with the criteria. If a decision changes, update the document with the code. Keep architecture boundaries and the rules of `AGENTS.md` and linked instructions.
5. Check the criteria with suitable automated or manual checks. Record commands and results, and unchecked scenarios with reasons. Do not mark a criterion done without confirmation.

## What to consider

- **API:** compatibility of existing clients, `/api/v1` and former routes, contracts, errors, authorization and the OpenAPI update per `tools/README.md`.
- **Data:** SQL Server schema, migration and the order of applying it; existing data, transactions and concurrent operations, if affected.
- **Clients:** behaviour on expected errors, session state and changes of WinForms or other clients, if part of the task.
- **Verification:** build the relevant projects separately; the whole solution does not build with `dotnet build` because of the SQL project. Tests are listed in `AGENTS.md`; state real checks and limits.
- **Secrets:** do not put credentials, tokens or real secret values into specifications and examples.

Describe only applicable items, marking the rest "not affected". After completion the document stays in the repository as a description of the result, not a separate source of rules contradicting the code. If a discrepancy is found, check actual behaviour and update the document or fix the implementation within the task.

## Index

Read this table and open a specification only for the needed topic. Current behaviour is defined by the code and `docs/assistant/`.

| Specification | About | State |
| --- | --- | --- |
| [deck-translation-language.md](deck-translation-language.md) | Deck translation language and native language | Fields checked in a live Desktop; saving through the API not checked |
| [translation-suggestions.md](translation-suggestions.md) | Translation suggestions when adding a card | Wiktionary deployed; live examples checked, coverage not measured |
| [deck-card-faces.md](deck-card-faces.md) | A card face for every deck | Implemented; no manual visual check |
| [flashcards-product.md](flashcards-product.md) | Card module: text and pronunciation, then audio cards | Order of stages accepted |
| [desktop-pronunciation.md](desktop-pronunciation.md) | Pronunciation in Desktop and the shared storage migration | Implemented; checks confirmed by the owner |
| [pronunciation-backend.md](pronunciation-backend.md) | Server pronunciation and shared audio storage | Implemented; voice rights for public launch not settled |
| [flashcards-stage-one.md](flashcards-stage-one.md) | Remaining work: real API, text path, grades and goals, pronunciation, FSRS and acceptance | Connection, text and pronunciation ready; gesture grades changed, goals and FSRS not started |
| [learning-targets-history.md](learning-targets-history.md) | Learning target and extended answer history | Implemented |
| [desktop-algorithm-choice.md](desktop-algorithm-choice.md) | Desktop: choosing a deck algorithm with explanations | Implemented |
| [fsrs.md](fsrs.md) | The FSRS algorithm | Implemented |
| [leitner.md](leitner.md) | The Leitner algorithm: rules and plan | Implemented |
| [reminders.md](reminders.md) | Review reminders on all devices | Stages 1–2 implemented; installed version not checked |
| [remove-sm2.md](remove-sm2.md) | Removing SM-2 and moving its decks to FSRS | Implemented |
| [audio-cards.md](audio-cards.md) | Audio cards: listening comprehension | Server ready, Desktop not started |
| [client-architecture.md](client-architecture.md) | Folders, shared client libraries, SOLID and its check | Implemented |
| [server-owned-rules.md](server-owned-rules.md) | What the server decides, not the client | Implemented |
| [desktop-client.md](desktop-client.md) | New Windows client on Avalonia: design, technologies, stages | Implemented except sounds, installer and updates |
| [desktop-api-session.md](desktop-api-session.md) | New client: real API, session, retry on failures | Implemented; checks confirmed by the owner |
| [desktop-parity.md](desktop-parity.md) | New client: all WinForms functions without a server, stages | Implemented except sounds |
| [desktop-decks.md](desktop-decks.md) | Decks, cards and editing | Visual match with training checked; not all themes and DPI checked |
| [desktop-words-catalog.md](desktop-words-catalog.md) | Avalonia: card catalog of words and adaptive details | Implemented; checks confirmed by the owner |
| [desktop-typewriter-theme.md](desktop-typewriter-theme.md) | New client: the "Typewriter" table | Implemented; not checked in a live window |
| [desktop-card-appearance.md](desktop-card-appearance.md) | New client: kind of cards, back, face and example | Implemented |
| [public-launch.md](public-launch.md) | Launch of 1.0 with a server on the internet | Draft; stages 1–3 done |
| [winforms-installer.md](winforms-installer.md) | Installer of the local WinForms for Windows x64 | Built; acceptance on a clean Windows not done |
| [desktop-offline-installer.md](desktop-offline-installer.md) | Separate local installer of Avalonia Desktop | Built and checked on the current machine |
| [offline-mode.md](offline-mode.md) | Local mode on SQLite: Avalonia and WinForms | Accepted; stages 1–5 of 6 done |
| [v1-readiness.md](v1-readiness.md) | "Back", counters for today, new-word limit, design | Implemented, some checks not done |
| [my-words-redesign.md](my-words-redesign.md) (large) | The "My words" screen | Implemented |
| [my-decks-workspace.md](my-decks-workspace.md) (large) | Adding words and managing decks | Implemented |
| [localization.md](localization.md) | ru, en-US, de, es | Implemented, some checks not done |
| [early-practice.md](early-practice.md) | Early practice of scheduled decks | Implemented |
| [training-answer-grades.md](training-answer-grades.md) | Revealing the answer and grades | Implemented |
| [train-yourself-interactions.md](train-yourself-interactions.md) | Table gestures and animations | Implemented; keys are in `docs/assistant/winforms.md` |
| [card-themes.md](card-themes.md) | Card and application themes | Implemented |
| [winforms-modern-design.md](winforms-modern-design.md) (large) | Common WinForms style | Implemented; "English only" overridden by localization |
| [api-winforms-baseline.md](api-winforms-baseline.md) (large) | Acceptance criteria of API and WinForms | Historical, acceptance 2026-12-21 |
| [api-winforms-test-plan.md](api-winforms-test-plan.md) (very large) | Manual plan of that acceptance | Historical |
