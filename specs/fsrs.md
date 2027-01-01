# FSRS as the third algorithm

**Status:** implemented, checked on a local server

**Updated:** 2026-12-29

Item 6 of the [flashcard plan](flashcards-stage-one.md). Relies on the [answer history](learning-targets-history.md).

SM-2 was [removed](remove-sm2.md) on 2026-12-30: everything said below about moving from it and back no longer applies.

## Problem and goal

A deck could use the weight-based algorithm and SM-2. FSRS estimates the difficulty and stability of memory of each word and schedules the repetition for the day when the probability of recall falls to a set value. Goal: choose it for a deck like the others, without breaking them.

## Decisions

Made by the owner on 2026-12-29.

| Question | Decision | Rejected alternative |
| --- | --- | --- |
| Place in the application | A third algorithm with code `Fsrs`; SM-2 and weight-based stay | Replacing SM-2: changes the schedule without asking |
| Calculation | Our own FSRS-6 scheduler in Application following [py-fsrs](https://github.com/open-spaced-repetition/py-fsrs) (MIT), verified against its results | NuGet `FSRS.Core` or `FsrsSharp`: ports by private authors, the algorithm version is not stated on their pages (checked 2026-12-29) |
| Parameters | The 21 default values of py-fsrs, target recall probability 0.90; no settings | Fitting on your history: too little data yet |
| Minute steps | None: intervals from one day, "Again" returns the card in the same training, as in SM-2 | Steps of 1 and 10 minutes: the application queue lives for days |
| Random interval fuzz | Off, so that the calculation is repeatable | — |
| A deck moved from SM-2 | Due dates are kept. On the first answer stability is taken from the SM-2 interval, difficulty from the ease factor | All words new again. Recalculation from history: old grades are inflated by gestures and history is incomplete |
| Return to SM-2 | The SM-2 schedule stays as before the move; words studied only in FSRS count as new | Reverse recalculation |
| Early practice | As in SM-2: does not move the schedule, except "Again" | Counting it by FSRS: two algorithms would behave differently |

## Scope

- In scope: the algorithm, its state, choice for a deck, help and names in four languages, local mode.
- Out of scope: parameter fitting, setting the target probability, load forecast, showing the future interval on buttons.
- WinForms is frozen: the algorithm appears there from the shared catalogue, no own texts about it are added. So an FSRS deck has no new-word limit field or early practice there.

## Scenarios and acceptance criteria

- [x] AC1. `Fsrs` is in the list of algorithms and can be chosen for a deck in both modes.
- [x] AC2. For given grade sequences stability, difficulty and interval match py-fsrs of the same parameter version.
- [x] AC3. A card offers "Again", "Hard", "Good", "Easy"; a quick answer records "Good".
- [x] AC4. The daily new-word limit, counters for today, early practice, undo and request repeat work.
- [x] AC5. After moving a deck from SM-2, words with a due date do not become new and do not use the daily limit.
- [x] AC6. Switching the algorithm does not delete the states of other algorithms.
- [x] AC7. Deleting a word, deck or account deletes the FSRS state.

## Implementation plan

- Application: `FsrsAlgorithm : IScheduledTrainingAlgorithm` and the pure calculation apart from storage; registration in the registry and `AlgorithmCodes`.
- Data: `WordFsrsParams` (word, stability, difficulty, lapses, last answer, due date); SQL Server migration `010`, SQLite migration, a row in `Algorithms`. Extend the lists in tests ([database.md](../docs/assistant/database.md)).
- Queue: for a word without FSRS state the due date is taken from SM-2.
- Clients: an entry in `AlgorithmPresentation` and help. The API contract does not change.
- Release order: migrations `009` and `010` before the new API.

## Verification of the result

2026-12-29: unit 421, local 43, integration 126, Desktop 134 (2 with a real API skipped), WinForms 129 passed; Desktop and WinForms built in Release.

| Criterion | Check | Result |
| --- | --- | --- |
| AC2 | `FsrsSchedulerTests` on values from py-fsrs `tests/test_basic.py` | Passed |
| AC1, AC3, AC4, AC6 | Shared scenarios in both modes, catalogue tests | Passed |
| AC5 | `LocalTests.Fsrs_TakesOverTheSm2DatesAndGivesThemBack` | Passed on SQLite; this move is not checked on SQL Server |
| AC7 | Cascading foreign key on the word | No separate test |

Live check 2026-12-29: a Desktop client with an off-screen window, the API from the branch and local SQL Server after migrations `009` and `010`; moving a deck from SM-2 kept the word's due date, four grades, undo and early practice work, the temporary account was deleted. Not checked by hand in a visible window.
