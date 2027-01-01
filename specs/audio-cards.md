# Audio cards: listening comprehension

**Status:** server implemented, Desktop not started

**Updated:** 2026-12-29

Stage 2 of the [card module](flashcards-product.md). Relies on [pronunciation](../docs/assistant/pronunciation.md) and the [answer history](learning-targets-history.md).

## Problem and goal

Now a word is always shown as text and sound can be played by a button. Recognizing a written word and recognizing it by ear are different skills. A card is needed where the word first only sounds, and spelling and translation open later.

## Proposed decisions

Agreed by the owner on 2026-12-29.

| Question | Proposal | Rejected alternative |
| --- | --- | --- |
| Where available | Desktop in server mode only. Local mode has no voicing (confirmed by the owner), the mode is not shown there | Add a voice to local mode: a separate large task |
| How to turn on | A "By text / By ear" switch on the training table, next to the deck choice. The mode is remembered on the device | A deck setting: one would have to open decks to change activity. A mixed queue: hard to know when headphones are needed |
| Progress | Separate: a second target of the word with its own algorithm state. Listening answers do not change text due dates and weights | Shared: success by text would postpone the listening check |
| Algorithm | The same as the deck's, with the same grades | A separate choice for listening |
| Which words get in | Words with at least one answer by text, in a deck with a supported language | All words: an unknown word by ear can only be guessed |
| New by ear | Its own daily counter with the same deck limit | A shared counter: listening would eat the new text words |
| Visible before turning | Only the sound icon and a replay button. No word, translation, explanation or mnemonic | — |
| After turning | The user chooses: word, translation or both; at least one is always on. Both by default. Owner's decision 2026-12-29 | Always the same |
| Where chosen | Next to the mode switch on the table; one setting for all decks, stored on the device | A setting per deck: it is a study habit, not a property of words |
| Look of the setting | Its own on every table (Casino, Evening, Day, Chess, Night, Typewriter), in the manner of that table's buttons: same materials, shapes and states. Set by the theme description, without checking its name in code. Owner's decision 2026-12-29 | One system switch on all tables |
| Explanation and mnemonic | Shown with the translation, as on an ordinary card; absent in the "word only" variant | — |
| Sound | Plays by itself when the card appears; replay by button and key, unlimited | Only by button: an extra action on every card |
| Cannot listen now | Switch back to "By text": nothing is recorded | "Skip" on every card |
| Sound not ready or not received | The card goes to the end of the queue, no answer; if none has sound, the table explains and offers text | Show text instead of sound: that would be a different check |

## Scope

- In scope: the table mode, separate state and counters, answer undo, early practice, translation into four interface languages.
- Out of scope: typing what was heard, voicing translations and sentences, recording one's own voice, slowed playback, local mode, WinForms.
- Homophones are not distinguished: the person gives the grade.

## Scenarios and acceptance criteria

- [ ] AC1. Before turning, the screen and accessible labels have no word, translation or hints.
- [ ] AC2. The card plays the word itself; replay creates no answer and does not change the schedule.
- [ ] AC3. A listening answer changes only the state of the "by ear" target; text due dates, weights and counters stay, and vice versa.
- [ ] AC4. Only words with a text answer and a supported language get into the listening queue.
- [ ] AC5. Undo returns the previous state of the target that was answered.
- [ ] AC6. Without ready sound no answer is recorded, and text training is available.
- [ ] AC7. Local mode and WinForms have no mode, their training does not change.
- [ ] AC8. An old client that names no target trains text; after the update previous states and history did not change.
- [ ] AC9. Deleting a word and an account deletes the states of both targets.
- [ ] AC10. After turning exactly the chosen is visible; both options cannot be switched off, the choice survives a restart.
- [ ] AC11. On each of the six tables the setting looks like its buttons, the on state is distinguishable, it is reachable from the keyboard and labelled.

## Implementation plan

Two iterations, each checked separately.

1. **Server.** `TargetKind.Listening = 1`. WeightBased, SM-2 and FSRS states get the key (word, target), existing rows become `Recognition`: SQL Server migration `011` and a SQLite migration. Algorithms, queue, counters and undo accept a target. API: an optional target in `candidates`, `status` and `review`, text by default; update OpenAPI and SDK. Apply the migration before updating the API.
2. **Desktop.** The switch, a card without text, autoplay, behaviour without sound, help and translations; the fake `SampleData` server.

Check: unit tests of algorithms and queue, `IntegrationTests` (moving states on SQL Server, target isolation), `LocalTests` (database update without loss), `Desktop.Tests` (hidden text, autoplay, no sound) and a live run with a real voice.

## Conditions and risks

- The Silero voices (Russian and German) are non-commercial: the same limit as for the pronunciation button ([specification](pronunciation-backend.md)).

## Verification of the result

Iteration 1 (server), 2026-12-29: unit 422, local 47, integration 127, Desktop 135 (2 with a real API skipped), WinForms 129 passed.

| Criterion | Check | Result |
| --- | --- | --- |
| AC3, AC4, AC5 | `LocalTests.Listening_HasItsOwnStateAndCounters` on three algorithms; HTTP test on SQL Server for SM-2 | Passed |
| AC8 | HTTP request without a target; SQL Server migrations over the old schema (weight) and SQLite (all three states) | Passed; moving SM-2 and FSRS with data on SQL Server not checked separately |
| AC9 | Cascading foreign key on the word | No separate test |
| AC1, AC2, AC6, AC7, AC10, AC11 | Desktop | Not started |

Migration `011` was not applied to the local SQL Server: apply it before starting the new API.
