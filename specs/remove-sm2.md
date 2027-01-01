# Removing SM-2

**Status:** implemented

**Updated:** 2026-12-30

## Problem and goal

SM-2 and [FSRS](fsrs.md) solve the same problem, and a choice between them tells the user nothing. FSRS stays; SM-2 is removed from the server, both clients and both databases.

## Decisions

Made by the owner on 2026-12-30.

| Question | Decision | Rejected alternative |
| --- | --- | --- |
| Where to remove it | Everywhere: the algorithm is shared by all clients | Only hide it from the choice: the code and two calculation paths remain |
| Decks on SM-2 | A migration moves them to FSRS, words stay | Delete the decks |
| SM-2 progress | Deleted with its table; words without FSRS state count as new | Convert to FSRS state: there are no real users yet |
| WinForms | The SM-2 entry is replaced by an FSRS entry, so the new-word limit and early practice remain | Leave the frozen client alone |

## Scope

The answer history (`TrainingReviews`) is kept. The FSRS calculation and the API contract do not change.

## Acceptance criteria

- [x] AC1. `Sm2` is not in the list of algorithms and cannot be assigned to a deck.
- [x] AC2. After the migration an SM-2 deck uses FSRS, its words are in place, and there is no `WordSm2Params` table (SQL Server and SQLite).
- [x] AC3. Undoing an answer recorded under SM-2 before the migration causes no error.
- [x] AC4. In WinForms an FSRS deck has the new-word limit and early practice.

## Release order

SQL Server migration `012` is applied together with the new API: the old API does not work without the table, and the new one does not know SM-2 decks. A local database is upgraded at start.

## Verification of the result

2026-12-30: unit, local, WinForms and Desktop tests passed (2 Desktop tests against a real API skipped); the API built, Desktop and WinForms built in Release. Integration tests on SQL Server in a container passed (127).

| Criterion | Check | Result |
| --- | --- | --- |
| AC1 | Algorithm catalogue and registration tests | Passed |
| AC2 | `LocalDataTests.TheSm2Removal_…` (SQLite), `MigrationTests.TheSm2Removal_…` (SQL Server) | Passed |
| AC3 | `TrainingTests.Undo_OfAnAnswerGivenUnderARemovedAlgorithm_Succeeds` | Passed |
| AC4 | `TrainingPresenterTests`, `FsrsLocalTrainingTests` | Passed; not checked in a visible window |
