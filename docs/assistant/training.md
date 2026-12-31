# Words, dictionaries and training

## Research and proposed direction

[Product direction](../product.md) retains WeightBased as the basic/default mode and scheduled practice as a choice. Accepted order: text cards plus pronunciation, then audio cards ([scope](../../specs/flashcards-product.md)). [Stage-one plan](../../specs/flashcards-stage-one.md) includes gradual grading, target-model and FSRS work. These are planned changes; [research](../research/README.md) is evidence, not current runtime behavior.

## Translation suggestions

Desktop server mode can request optional translation suggestions when adding a word. The selected deck supplies its translation language by default; the user can change it for a lookup and triggers the lookup; the entered word is sent through the API to Wikidata Lexemes. Results first use explicit sense-to-sense links; if none exist, the server proposes words tied to the same concept and marks them approximate. The API returns approximate candidates only when the client explicitly opts in, so older clients do not display them as certain. Both can include an English gloss; coverage and accuracy are incomplete. Selection fills an empty translation line or adds one within the existing limit, leaving entered text intact. Local mode has no lookup and keeps manual entry. The API limits requests; an unavailable source does not prevent adding a card. See [specification and verification](../../specs/translation-suggestions.md).
## Word and dictionary changes

Use GET /api/v1/words/{wordId} before editing. A paged list contains only the primary translation. PUT /api/v1/words/{wordId} replaces the value and complete entry list in place. Pass the original dateModified unchanged as expectedDateModified. A stale write returns 409 with word.stale. Re-read before resolving a conflict. Never delete and recreate the word during editing because doing so removes progress and history.

The first Translation entry supplies the primary translation. Words may have no translations or only other entry kinds. Changing dictionary language updates its existing words in the same transaction. The last dictionary can be deleted after confirmation.

## Core Domain Concept: Pluggable Training Algorithms

Each `Dictionary` references an `Algorithm` (FK `AlgorithmId → Algorithms.ID`) that selects a training algorithm at runtime via `ITrainingAlgorithmRegistry`. The algorithm-specific data lives in **satellite tables** (1:1 with `Words`), not on `Words` itself, so a word can carry parameters for multiple algorithms in parallel and switching algorithms doesn't destroy prior progress.

The `Algorithms` table is a small lookup of `(ID, Code)` pairs. The string `Code` (e.g. `"WeightBased"`, `"Fsrs"`) is the stable identifier exposed to all upper layers (Domain DTOs, API contracts, WinForms). The integer `Id` only exists inside `DataAccess`/SQL for proper normalisation. On the API host, **`DictionaryService`** resolves `Code → Id` for writes (via `IAlgorithmRepository.GetIdByCodeAsync` and `ITrainingAlgorithmRegistry`), passes the FK into `IDictionaryRepository`, and **`DictionaryRepository`** persists it; reads still map `Id → Code` via the `Algorithm` navigation property. The lookup table is **auto-seeded at API startup** by `AlgorithmsSeeder` (which iterates `ITrainingAlgorithmRegistry.All` and inserts any missing code), so a new algorithm needs no manual SQL for that table — see the steps below.

Available algorithms:

- **`WeightBased`** (default, free). `WordWeightBasedParams.Weight` (0–`WeightBasedAlgorithm.MaxWeight = 10`) represents how much attention a word needs: **higher weight ⇒ less known ⇒ shown more often**. Candidates are sampled from the **full pool** (not a top-N batch) using Efraimidis–Spirakis weighted reservoir sampling: each card is keyed by `key = -ln(U)/(weight+1)` and the `limit` smallest keys are picked. New cards (no `WordWeightBasedParams` row yet) are treated as `NewCardWeight = MaxWeight/2 = 5` so they surface promptly without dominating an entire session and never starve. Review grades adjust weight: `Again`/`Hard` → +1 (capped at `MaxWeight`), `Good` → -1, `Easy` → -2 (floored at 0). Supported grades: `Again`, `Good`.
- **`Fsrs`** (free) — FSRS-6 in `FsrsScheduler` (pure, checked against py-fsrs values); `WordFsrsParams` holds stability, difficulty, lapses and dates. Candidates are words whose `NextDueAt <= UTCNOW` (or never reviewed). Supported grades: `Again`, `Hard`, `Good`, `Easy` ([spec](../../specs/fsrs.md)). It replaced SM-2 ([removal](../../specs/remove-sm2.md)); undo of an answer recorded under a removed algorithm drops the history row and restores nothing.
- **`Leitner`** (free) — five boxes, `Again` and `Good`; the rules are pure in `LeitnerBoxes`, the state is in `WordLeitnerParams` ([spec](../../specs/leitner.md)). The frozen WinForms has no wording of its own for it, so there a Leitner deck has no early practice, daily-limit field or help.
- **Targets** (`TargetKind`): `candidates`, `status` and `review` take a target, recognition by default. Listening has its own state, queue, daily new words and undo; it needs a language with a voice (`SpokenLanguages`) and an earlier recognition review ([spec](../../specs/audio-cards.md)).

Scheduling algorithms (FSRS, Leitner) support explicit early practice. Candidate selection may include future cards when requested; a successful review before `NextDueAt` preserves the scheduled parameters, while `Again` counts as usual. Both are still recorded in review history. The training status endpoint reports the earliest due date, the due and new card counts for the selected scope, and the number of reviews since `dayStart`.

A scheduling algorithm introduces at most `Dictionaries.NewWordsPerDay` never-reviewed words per day. A word counts against the limit when its review since `dayStart` has `PreviousState = "none"`. Due cards come before new ones. The client sends its local midnight as `dayStart`; the default is the UTC day.

A forgotten scheduled card is set for tomorrow, and the client adds it to the end of the current batch: the card carries `RepeatGrades` from the server.

### Undo

`DELETE /api/v1/training/review/{reviewId}` undoes a review. ApplyOnceAsync stores the algorithm state from before the review in `TrainingReviews.PreviousState`. UndoAsync restores it through `IWordTrainingAlgorithm.RestoreStateAsync` and removes the history row. Only the latest review of a word can be undone; otherwise the API returns 409 `training.undo_unavailable`. Each algorithm implements CaptureStateAsync and RestoreStateAsync.

An algorithm that postpones cards implements `IScheduledTrainingAlgorithm`, which adds early practice and the next due date; TrainingService relies on that interface, not on algorithm codes. Its repository derives from `ScheduledParamsRepository`, which holds the queue, early practice and the daily limit; the state entity implements `IScheduledCardState`.

Algorithms return ordered candidate IDs. TrainingService merges them round-robin and loads only the final selection through IWordRepository.GetByIdsAsync. Each training card carries AlgorithmCode and SupportedGrades. Enforce supported grades on the server.

TrainingReviewRepository.ApplyOnceAsync checks ownership and locks the word (UPDLOCK) and dictionary (HOLDLOCK) during the SQL transaction that updates algorithm state and records history. All review writes must use this transaction and the same scoped context. Reuse ReviewId when retrying the same answer. Reusing the ID for another payload returns 409. Legacy clients omitting it submit a new review on every call. Deleting a word cascades to its history. A review also stores what was tested and how it was answered; the client reports `AnswerShown` and `GradeSource`, and null means unknown ([spec](../../specs/learning-targets-history.md)).

### Training scope: single dictionary vs. all dictionaries

At the service / API / WinForms boundaries the "which dictionaries to pull from" choice is expressed as a `DictionaryScope` value type (`Domain/Models/DictionaryScope.cs`) — never as a nullable `int? dictionaryId`. The two cases are named (`DictionaryScope.All` vs `DictionaryScope.Single(id)`) so callers can't accidentally mean "all" when they meant "unset".

`DictionaryScope` implements `IParsable<T>`, so ASP.NET Core binds it directly from the query string with no custom binder: the wire format is `?scope=all` or `?scope=42`. `HttpTrainingClient` builds the same URL via `scope.ToString()`. When scope is omitted on the API the default is `DictionaryScope.All` (matches the WinForms's "All decks" selection default).

Algorithm and repository layers use int? dictionaryId internally. For DictionaryScope.All, TrainingService shuffles dictionaries before selecting candidate IDs sequentially because all algorithms share the request-scoped DbContext. The training limit and word page size are each 1–200.

When adding a new algorithm:

1. Create a satellite table `Word<Algo>Params` with `WordId` PK + FK to `Words(ID)` and `ON DELETE CASCADE`.
2. Add a Domain entity, repository interface, and EF Core configuration mirroring the existing pair.
3. Implement `IWordTrainingAlgorithm` under `Application/Services/Algorithms/`. Pick a unique `Code` constant; expose its `AlgorithmInfo` (display name, description, cost, supported `ReviewGrade`s). Implement `IScheduledTrainingAlgorithm` instead if it schedules due dates.
4. Register both the repository (in `DataAccess.DependencyInjection`) and the algorithm (in `Application.DependencyInjection.AddTrainingAlgorithmsScoped`).
5. The `Algorithms` row is created automatically on next API startup. Nothing extra in SQL.
6. In `Info`, declare `HasSchedule` and `RepeatGrades`; clients follow them and never test the code.
7. Add an `AlgorithmPresentation` entry in `VocabularyTrainer.Presentation` for its names, help text and grade labels.
