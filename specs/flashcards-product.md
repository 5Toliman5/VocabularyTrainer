# Completing the flashcard module

**Status:** the order of stages is confirmed: text cards and pronunciation, then audio cards. Text cards with pronunciation work; gestures, learning targets, FSRS and audio cards are not started ([plan](flashcards-stage-one.md)).

**Updated:** 2026-12-29.

## Problem and goal

The owner's first goal is to bring the standalone card scenario and its additional capabilities to readiness, then move to other large learning modules. The user should find it convenient to write down a met word and translation, keep them and recall them in a suitable rhythm. Modes may differ in the organization of practice while keeping one material.

Vision and accepted decisions: [product direction](../docs/product.md). Scientific grounds and limits: [research report](../docs/research/language-learning.md). Its initial ranking of features is not an approved development plan.

Now the server and the shared client part support WeightBased and SM-2, history, undo and early practice ([training.md](../docs/assistant/training.md)). Avalonia works with the API or a local database ([desktop.md](../docs/assistant/desktop.md)). Concrete UI and current gestures are defined by existing specifications, including [training-answer-grades.md](training-answer-grades.md).

## Confirmed basis

- A card with the studied word or expression and a translation is a useful product scenario on its own.
- Free practice by WeightBased stays basic and the current default. Irregular use is a normal scenario.
- Scheduled practice by SM-2 and algorithms chosen in future is available additionally; not required of all users.
- Having all possible algorithms is not a condition of readiness. The set of the next stage is fixed separately; the starting base now is WeightBased and SM-2.
- Stage 1 is text cards and pronunciation; stage 2 is audio cards before moving to other large learning modules.
- FSRS, changed grading gestures and a new model of learning targets are planned gradually. The order of dependencies is in the [first stage plan](flashcards-stage-one.md); particular technical solutions are still to be written.

## Boundary of the first stage

Below is the expected result of the agreed direction. Current state, remaining work, checkpoints and concrete criteria are in the [plan](flashcards-stage-one.md). Neither the table nor acceptance of the stages means the functions are already implemented.

| Area | What counts as complete |
| --- | --- |
| Material | Create, find, change and delete a card and deck; fixing an existing card keeps its identity and history by a stated policy |
| Saving | Data and progress survive closing the client; loading, error, retry and no connection are clear; full independent offline work is a separate scope |
| Free practice | Start without a schedule, recall, open the answer, grade, undo a mistaken action and finish at any moment |
| Interval practice | Available cards, grades, next chance to repeat, early practice and return after a break are clear |
| Algorithm choice | The meaning of the choice is explained, switching does not lose saved parameters; after a break old state may need a new answer and is not declared current knowledge automatically |
| Accessible controls | Clear labels, keyboard and existing gestures; grades do not depend on knowing hidden interface rules |
| Pronunciation | An optional button playing the studied word or expression with an explicitly chosen language, with replay and loading and unavailability states |
| Check | Real client, API and storage, restart, long break, request error, deck and algorithm change checked; a prototype on a fake does not count |

The new target model and FSRS are planned iterations. Further exercise types, examples, the reverse direction and diagnostics of hard cards need their own scope. This document does not cancel the earlier postponement of import and offline and does not silently make them mandatory for the next version.

## Audio: two different capabilities

### A. Pronunciation as help on a text card

The user sees a word and hears a sample by a button. This is a property of presenting an existing card. Playback itself is no correct answer and does not change weight or schedule. If listening revealed the target answer of a particular task, it is help, not independent recall.

Owner's decision: include in the first stage after the text cycle is stable. The user may not use sound at all. Unavailable voicing must not close ordinary text practice. Choosing a provider and language coverage needs a small technical research; "one button" does not mean a known small amount of backend work.

### B. An audio card as a separate question type

The user hears the studied word or expression, sees no spelling or translation, tries to understand the meaning, then opens the text and answer and grades the result. This is the first proposed audio scenario. Blind control of the whole application, background listening, dictation, speech recording, ASR and pronunciation assessment are not part of it automatically.

Owner's decision: the second stage of the same card module, before other large learning modules. It uses the same material and audio base but sets its own test conditions, queue and listening progress. No second dictionary with the same words should be created by hand. Success on a text card is not counted automatically as audio success; the strategy of carrying initial state between modes needs a separate decision.

The name "audio cards" does not guarantee learning without a screen at all: the minimal scenario still assumes revealing the answer and ordinary control. A full mode for a walk or a trip needs separate design.

### Why this order

The text cycle gives a stable base. Pronunciation adds concrete help while keeping the simple path. Then the audio question adds a new testable skill on a prepared base. It is not recommended to postpone all audio decisions until many other text modules exist: audio has its own states, answer conditions and progress requirements.

Card readiness is recorded by stages, within which finished intermediate versions are allowed. The text core can be checked and used before the other iterations are done; the first stage as a whole includes pronunciation. An intermediate release without it does not mean the whole first stage is done.

## Architectural guides, without premature implementation

- Distinguish card content, form of presenting the question (text or audio), answer conditions and the selection and repetition algorithm. WeightBased and SM-2 organize practice; audio is a form of question. Any combination still needs its concrete rules checked.
- Modes use one content; memory and observations must allow telling text from listening comprehension. The sample button needs no separate memory.
- Text language is required for the right choice of voice; provide an explicit correction for ambiguous pronunciation and language variants. Auto-detection is not the only source of truth.
- Playback and UI states are client side; external credentials, quotas and provider integration are server side. The option (local or server speech, recordings, cache) is not chosen yet. Reuse ready audio where the source allows.
- Keep a portable link or identifier of the audio resource and its language or variant, not only a temporary provider URL. Refine the needed data first; do not add a universal media platform at once.
- Table and animation sounds and pronunciation of study material are different capabilities. The existing decision on CC0 interface sounds chooses no pronunciation source and does not close the audio card question.

## Scenarios for future acceptance

The criteria below describe two stages; checkmarks appear only after actual checking. Detailed acceptance of the first stage is in the [plan](flashcards-stage-one.md).

- [ ] The user saves a card, closes the client, opens again and continues with the saved content and progress.
- [ ] In WeightBased one can start after a two-week break without having to pass a calendar debt or turn on interval mode.
- [ ] In SM-2 after a break the actual available repetitions and a clear way to continue are visible; missed days by themselves are not recorded as a failed answer.
- [ ] Opening the answer, playing a sample, grading and undoing have distinct consequences; a retry does not duplicate a review.
- [ ] Changing a supported algorithm keeps existing parameters; the concrete return policy is checked and explained.
- [ ] Without audio or on an error getting it, ordinary cards are available and the sound state is explained.
- [ ] Stage 2: in an audio question spelling, translation and other obvious hints are hidden until revealing; replay is controllable, results differ from text practice.

## Implementation and further refinement

The first stage follows the [plan of text cards and pronunciation](flashcards-stage-one.md): real connection, finishing the text path, gradual change of grades and model, pronunciation, FSRS and acceptance. Order and checkpoints are recorded there; the list is not duplicated here.

For the second stage define separately the unit of progress, grades, hint rules and combinations with algorithms. Create a focused audio card specification before implementation. This document by itself changes nothing in the API or schema.

## Check of the document

No implementation or user acceptance was done. The accepted order of stages and the gradual development of algorithms, grades and learning targets are recorded. Documentation checks passed; their exact scope and result are in the check section of the concrete first stage plan. Runtime code was not changed, no build was run.
