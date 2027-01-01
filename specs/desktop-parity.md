# New client: porting WinForms functionality without a server

**Status:** screens and actions ported, no sounds; the owner reported the checks complete (2026-12-29), separate items were not re-checked

**Updated:** 2026-12-26

## Problem and goal

`src/clients/windows/VocabularyTrainer.Desktop` can so far only do a demo table on eight words. Goal: all screens and actions of WinForms 0.9.0 in the new client, on in-memory data, so that connecting the server later is a replacement of registrations, not a rework of screens. These are stages 3–7 of [desktop-client.md](desktop-client.md), done without a backend.

## Scope

- In scope: the whole training, deck choice, decks, adding words, "My words", account, sign-in, appearance, three languages, settings.
- Out of scope: server requests, DPAPI and a real session, offline mode as a feature, import and export, installer, changes to WinForms and API.
- Decisions already taken on the table's look are not revisited: [desktop.md](../docs/assistant/desktop.md), [decisions.md](../docs/decisions.md). The owner liked what is there.

## How to do without a server

Screens and models depend only on existing interfaces: `IWordsClient`, `IDecksClient`, `ITrainingClient`, `IAlgorithmCatalog` (`Client.Core`), `IAccountClient`, `IAccountSettingsClient` (`ApiClient`). The queue, "Back" and early practice are run by the real `WordTrainerService`; the prototype's `TrainingSession` and `Word` are removed.

The fakes live in `src/clients/windows/VocabularyTrainer.Desktop/Fakes/` and are registered in one place:

- one shared in-memory store: decks of both algorithms and at least one empty, hundreds of words in different languages (for search and loading more), all three kinds of translations, strings of maximum length;
- the schedule is a simple imitation, not a copy of server algorithms (the client does not reference `Application`);
- errors and `ErrorCodes` as in the API: duplicate name, stale word, wrong code from e-mail; a delay and "server unavailable" can be switched on to check states;
- sign-in accepts any non-empty data, the e-mail code is fixed and shown in demo mode. Real passwords are saved nowhere;
- after a restart data returns to the initial; only interface settings are saved in `%LOCALAPPDATA%\VocabularyTrainer.Desktop`.

## What we port

The source of truth on behaviour is the WinForms presenters; read the corresponding one before a stage. Another agent is editing them now (training and SM-2 early practice), so reread the code and [early-practice.md](early-practice.md) instead of relying on this list.

| Area | Behaviour |
| --- | --- |
| Training | Grades after revealing: "Again", "Good", for SM-2 also "Hard" and "Easy"; without revealing, "I remember" and discard, which since 2026-12-29 give "Good". All kinds of translations on the back. "Back". A new round gathers the discard itself. Empty queue: reason, next review, "Review now", session summary. Today: due, new, reviewed. Algorithm help. Deletion with a confirmation that can be turned off. An answer error does not lose the card |
| Keys | As in the [winforms.md](../docs/assistant/winforms.md) table |
| Deck choice | All decks or one; colour, algorithm, word count; changing clears the table |
| Decks | List, creation (name, language with search, algorithm, colour), change (also new words a day for SM-2), deletion with the word count; the last cannot be deleted |
| Adding a word | Word, several lines "translation / explanation / mnemonic", deck, "Pin", hints, limits from `ValidationLimits` |
| My words | Search over words and translations, filters (deck, language, dates, "today", "30 days") with chips and reset, sorting by five columns, loading by 50, details, editing and deletion; states of loading, emptiness, error and retry; selection and scroll are kept after an edit |
| Account | Name, password change, sign-in methods (add e-mail by code, remove), sign out, sign out everywhere, language, version |
| Sign-in | Sign-in, registration by code, password reset, busy state and errors |
| Appearance | Table theme (day, evening, night, chess, casino) and card face (the four WinForms themes and medallions); kind of cards and back are chosen per deck in "Appearance" and deck settings ([kind of cards](desktop-card-appearance.md)), a new or unconfigured deck gets playing cards with a red back; the choice is saved. "Night" is a black table, everything in grey tones, cards included; "evening" is a dark table with a dim lamp on the right, colours and the chosen face are kept but muted. WinForms application themes are not ported |

## Design

- MVVM with CommunityToolkit.Mvvm: screen models without Avalonia, checked by ordinary tests. The interface is still built in code.
- `CasinoTable` stays a view: state and decisions move to `TrainingViewModel`, movements into separate classes as they grow.
- Texts only from resources (ru, en-US, de); Russian and other strings are taken from the WinForms `resx` and rewritten where controls differ.
- Lists, fields and dialogs get a common set of casino club styles instead of standard Fluent.
- Animations do not block input longer than needed and are switched off with Windows effects.

## Plan

Every stage ends with a Release build, tests, screenshots to the owner and a documentation update.

| No. | Stage | Done when |
| --- | --- | --- |
| 0 | Commit the current state separately from WinForms edits (at the owner's request) | the branch holds the prototype |
| 1 | Base: DI, fakes and their tests, resources in three languages, settings, `TrainingViewModel` on `WordTrainerService` | the table works as now but on the new interfaces |
| 2 | Training to parity: grades, translations, "Back", empty queue, early practice, counters, help, keys, deck choice | AC1, AC2 |
| 3 | Sketches of navigation and other screens in the club style, 2–3 variants | **the owner's decision; do not go further without it** |
| 4 | Navigation, common elements, decks and adding words | AC3 |
| 5 | "My words" | AC4 |
| 6 | Sign-in and account | AC5 |
| 7 | Appearance: "evening" and "day" tables, backs (Blender renders) | AC6; back sketches accepted |
| 8 | Polish: scaling, accessibility, effects off, smoothness | AC7, AC8 |

## Acceptance criteria

- [ ] AC10. Hover tooltips, highlighting of found text, a message about a word that left the filter, error log and voicing of word and answer (comparison with WinForms 2026-12-26). The "words per page" choice is not ported: in WinForms it was not shown and loading always went by 50.
- [ ] AC1. Every "Training" row and every key work on the fakes.
- [ ] AC2. "Back", repeating a forgotten SM-2 card and early practice are done by `WordTrainerService`, not client code.
- [ ] AC3. A deck can be created, changed, deleted; a word with three kinds of lines added and trained at once.
- [ ] AC4. Search, filters, sorting, loading more, editing and deletion, including empty and error states.
- [ ] AC5. All sign-in and account scenarios, including errors.
- [ ] AC6. Five tables, card faces and deck backs are chosen and saved.
- [ ] AC7. 100–200 %, minimum window, three languages, keyboard only, effects off: no cut text and no dead ends.
- [ ] AC8. Frame measurement in a visible window and the owner's judgement.
- [ ] AC9. No screen references the fakes directly: replacing them with `AddApiClient` does not change views and models (a dependency test).

## Open questions

- Navigation: tabs, objects on the table or "rooms", decided at stage 3.
- Grade buttons: four chips or something else, a sketch at stage 2 before implementation.
- Sound, product name and icon.

## Risks

- Smoothness already falls short: frames 8–25 ms, shadows added load. Measure after every stage, not at the end.
- Long texts on a perspective card: wrapping, shrinking and scrolling are needed, check at maximum lengths.
- Fakes diverging from the API: repeat error codes and limits from `Common`, do not rewrite algorithms.
