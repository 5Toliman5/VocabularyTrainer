# The Leitner algorithm

**Status:** implemented; checked by automated tests, the algorithm choice reviewed on headless snapshots.

## Goal and scope

Add a per-deck `Leitner` algorithm with clear levels and fixed intervals. It complements WeightBased and FSRS, does not replace them and does not become the default. The intervals and rules below are design assumptions for the first version, not a claim that they are optimal or compare well.

In scope: server and local modes, choice and help in Desktop, recognition and the "by ear" target where available. Out of scope: interval settings, moving progress between algorithms, training a model and comparing effectiveness with FSRS. WinForms is frozen: use the shared catalogue and the client's existing capabilities, adding no separate interface.

## Rules of the first version

State is separate for each pair "word, learning target": level 1–5 and the next due time in UTC. No state means a new card; it can be offered at once. On its first successful answer it gets level 1. The next due time is counted from the moment of the accepted answer, intervals are exact 24-hour days.

| Level | Interval after the level is assigned |
| --- | --- |
| 1 | 1 day |
| 2 | 3 days |
| 3 | 7 days |
| 4 | 14 days |
| 5 | 30 days |

Only `Again` and `Good` are supported. For a studied card `Good` raises the level by one, but not above 5; `Again` returns to level 1. For a new card both answers create level 1. Every such answer recalculates the due time by the table; at the top level a successful answer sets another 30 days. `Again` also returns the card to the end of the current batch through the existing `RepeatGrades` mechanism. A quick successful answer is `Good`; the server rejects unsupported grades.

Ordinary practice offers new cards and cards due at `<=` the current UTC time. Due cards come first, then new ones; the common hand-out limit and the deck's existing daily new-word limit apply. Each learning target has its own state and daily counter; availability of the "by ear" target follows its existing conditions. A mixed selection of decks keeps the common TrainingService rules.

Early practice is started explicitly through the existing mechanism for scheduled algorithms. For a card not yet due, `Good` keeps level and due time; `Again` returns to level 1 and sets the due time a day later. Both answers are recorded in history. A due time equal to now counts as an ordinary, not an early answer.

When a deck switches to `Leitner`, the state of other algorithms is not converted: cards without Leitner state count as new. Switching back keeps the former state of every algorithm. Undoing the last answer restores the previous level and due time or deletes the state created by the first answer; the limits of the existing undo and idempotency mechanisms stay.

## Acceptance criteria

- [x] AC1. `Leitner` can be chosen for a deck in server and local modes; existing decks keep their algorithm. Desktop shows the localized name, help and two grades.
- [x] AC2. A new card and sequences of `Good`/`Again` give levels and due times by the table, including the boundaries of levels 1 and 5; other grades are rejected.
- [x] AC3. The ordinary queue respects due time, priority of studied cards and the daily limit; status and next date agree with the queue. `Again` repeats in the current batch.
- [x] AC4. An early `Good` keeps the state, an early `Again` recalculates it; both answers get into history.
- [x] AC5. State and daily limit are separated by learning target; existing restrictions of listening training are respected.
- [x] AC6. Repeating a request with the same identifier does not change state twice; undo of the first and a later answer restores state correctly, and an invalid undo is rejected.
- [x] AC7. Switching algorithms keeps their independent states; deleting a word, deck and account deletes the Leitner state.
- [x] AC8. Existing clients and routes keep working; the algorithm is available through the existing catalogue without new required request fields.

## Implementation plan

1. Refine the interfaces of schedule, queue, targets and migrations by the current code. Separate the pure calculation of level and due time, add `IScheduledTrainingAlgorithm`, `HasSchedule`, `RepeatGrades` and register the algorithm.
2. Add state and a repository keyed "word, target" with cascading delete and level constraints; wire EF and both providers. Prepare the next free SQL Server migration and a SQLite migration, add the script to the lists of `SqlServerFixture` and `MigrationTests`. Check that the algorithm catalogue is seeded in both modes.
3. Connect queue, status, limits, early practice, atomic history recording and state restore to the existing shared mechanisms. No client branching on the algorithm code.
4. Add an `AlgorithmPresentation` entry and texts in ru, en, de, es; check the choice in Desktop and compatibility of the frozen WinForms. The contract is expected to stay; if it changes during implementation, update OpenAPI and SDK by `tools/README.md`.
5. Update the training reference and other affected documents if needed; record actual results here and in the index. Apply the SQL Server migration before starting the updated API.

## Check plan

| Criteria | Check |
| --- | --- |
| AC2, AC4 | Unit tests of transitions, the first card, level and time boundaries, early answers and unsupported grades with controlled time. |
| AC1, AC3–AC7 | SQLite local mode tests and SQL Server integration tests: queue, limit, targets, history, idempotency, undo, switching and cascading delete. SQL Server only Testcontainers with Docker running. |
| AC1, AC3, AC8 | Catalogue and Desktop tests, scenarios of existing clients and API; check mixed decks and hints in four languages. |
| All | Build the API and affected clients; after WinForms changes always build it in Release. Record command and manual check results, including skips and reasons. |

Checked on 2026-12-31:

- `dotnet test`: UnitTests 431, LocalTests 52, IntegrationTests 129 (SQL Server in Testcontainers), Desktop.Tests (161, of which 2 skipped by the suite itself), WinForms.Tests 129, no failures.
- Release builds of API, WinForms and Desktop without warnings.
- Coverage: the Leitner rules, algorithm and repository are exercised by tests fully or almost fully.
- The algorithm choice and the new-words field in Desktop were reviewed on headless snapshots (English). Help and the two grades are checked by text tests, not viewed on screen.
- Migration 013 applied to the owner's local database. The API with the new code was deployed to local IIS.
- Leitner did not change the API contract.
- WinForms (frozen) was not changed: a Leitner deck trains there with two grades, but without early practice, the daily limit field or help.
