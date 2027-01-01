# Learning target and extended answer history

**Status:** implemented

**Updated:** 2026-12-29

Item 4 of the [flashcard plan](flashcards-stage-one.md); done before FSRS and audio cards.

## Problem and goal

`TrainingReviews` stores the word, deck, algorithm, grade, time and previous state. The history does not show what exactly was tested, whether the person revealed the answer, or against which word content they answered: editing a word keeps both history and algorithm state. FSRS and new kinds of cards will rely on this history, so what is missing must be recorded in advance: it cannot be restored later.

## Decisions

Agreed by the owner on 2026-12-29.

| Question | Decision | Rejected alternative |
| --- | --- | --- |
| What is a target | A pair (word, kind of test). There is one kind now: recognition, recall the translation from the word. In history it is the number `TargetKind` | A separate table of targets: there are exactly as many targets as words now. It will be needed with the state of a second kind, that is with audio cards |
| Was the answer seen | `AnswerShown`: yes, no or unknown | — |
| How the grade was given | `GradeSource`: quick action ("I remember", click, →, discard), a button or key chosen by name, unknown | Record every gesture separately: gives the algorithm nothing |
| What content was on the card | `ContentDate`: `Words.DateModified` at the time of the answer. Later one sees that the word was changed since | Keep copies of the text: extra personal data with no use |
| Editing a word | As now: history and state stay. The application cannot tell a typo fix from a new meaning | Automatic reset |
| Undone answer | As now: the record is deleted and takes no part in learning | A "cancelled" mark: complicates every history query |
| Old records | New fields are empty (`NULL` = unknown); an empty `TargetKind` reads as recognition, because there were no other cards | Fill with guesses |

## Scope

- In scope: new fields, their recording by server and local mode, sending from Desktop.
- Out of scope: a history screen and statistics, resetting word progress, "Skip", answer duration, algorithm parameter version (needed in the FSRS specification), schedule changes.
- WinForms is frozen: its answers keep unknown `AnswerShown` and `GradeSource`.

## Scenarios and acceptance criteria

- [x] AC1. An answer from Desktop after turning the card saves "answer seen", without turning "not seen".
- [x] AC2. "I remember" and discard save the source "quick action", buttons and keys 1–4 "chosen".
- [x] AC3. A request without the new fields (old client) is accepted, the fields stay empty.
- [x] AC4. The saved `ContentDate` equals the word modification date at the time of the answer; after an edit new answers get the new date, old ones do not change.
- [x] AC5. Repeating a request with the same `ReviewId` creates no record and changes no saved fields.
- [x] AC6. After the update old records and the schedule did not change; SQLite is copied before the update.
- [x] AC7. Server and local mode give the same history.

## Implementation plan

- Data: four nullable columns in `TrainingReviews`; SQL Server migration `009`, the first SQLite migration after `Initial`. Extend the migration lists in tests ([database.md](../docs/assistant/database.md)). Apply before updating the API.
- API: optional `answerShown` and `gradeSource` in the answer request; `TargetKind` and `ContentDate` are set by the server. Update OpenAPI and SDK ([tools/README.md](../tools/README.md)).
- Clients: `IWordTrainerService.ReviewCurrentWordAsync` gets these two values; `TrainingViewModel` knows `Revealed` and which action called it.
- Security: the new fields are deleted with the history records (word, account), as now.

## Verification of the result

2026-12-29: unit 417, local 41, integration 125, Desktop 133 (2 with a real API skipped), WinForms 129 passed; Desktop and WinForms built in Release.

| Criterion | Check | Result |
| --- | --- | --- |
| AC1, AC2 | `Desktop.Tests`, training model with a fake server | Passed |
| AC3 | Existing API tests and shared scenarios without the new fields | Passed |
| AC4, AC5 | `LocalTests` (`History_KeepsWhatWasAnsweredAndHow`), `IntegrationTests` (recording on SQL Server) | Passed |
| AC6 | `MigrationTests`; `LocalTests` upgrades a database of the first migration and checks the copy | Passed |
| AC7 | One recording code, checked separately on SQLite and SQL Server; shared scenarios do not read history themselves | Passed indirectly |

Not checked: a live application with a real server. Migration `009` was not applied to the local SQL Server; apply it before starting the new API.
