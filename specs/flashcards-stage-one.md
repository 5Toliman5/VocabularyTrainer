# Stage 1: text cards and pronunciation

**Status:** items 1, 2 and 5 done (the owner reported the checks complete on 2026-12-29); items 3, 4 and 6 done; on 2026-12-29 the owner confirmed that stage acceptance passed (results of T1–T10 are not recorded one by one).

**Updated:** 2026-12-29.

## Stage result

The user signs in to a real account, adds a met word or expression with a translation, finds and fixes a card, studies in free or a chosen interval mode, listens to pronunciation and continues after a restart or a long break. Material and accepted answers are saved on the server. Audio questions with initially hidden text belong to stage 2.

Grounds: [product decisions](../docs/product.md), [card module boundaries](flashcards-product.md), [research](../docs/research/language-learning.md). The owner's later clarification: FSRS, changed grading gestures and a new model of learning targets are **planned gradually**, not struck from development.

The plan below places these changes inside the development of the text direction, with a separate working checkpoint after each iteration. This is a proposed order of dependencies, not a claim that all technical options are already chosen. An intermediate release of the text core with current algorithms is possible; it does not mean further accepted directions are cancelled. We move to the next large direction, audio cards, after completing and accepting the agreed text stage.

## What exists and what is left

| Area | State on 2026-12-29 | Left |
| --- | --- | --- |
| Real API and session in Avalonia | Ordinary mode; [desktop-api-session](desktop-api-session.md) | — |
| Local mode without a server | Added apart from this plan; [offline-mode](offline-mode.md) | Acceptance by that specification |
| Text cycle, WeightBased and SM-2 | The owner reported completion | — |
| Pronunciation | Server and Desktop; [reference](../docs/assistant/pronunciation.md). Local mode has none | Silero voice rights before public launch |
| Gestures and grades | Former behaviour: maximum grade before revealing and on discard | Item 3 |
| Learning targets and history | Algorithms and review are bound to WordId | Item 4 |
| FSRS | [Exists](fsrs.md) | — |

## Order of work

Sections 1, 2 and 5 are done and left as a description of scope.

### 1. Connect Avalonia to real data

**State:** done.

To do:

- Add ordinary API address configuration and registration of the existing ApiClient. Keep FakeBackend for an explicit demo/test mode, without an unnoticed return to demo data on a server error.
- Implement protected storage of the refresh token for Windows. Reuse the WinForms approach without making Desktop depend on WinForms. Rules in [authentication.md](../docs/assistant/authentication.md).
- Fix scope creation for restore, sign-in, working session and sign-out. Do not resolve the real scoped AccountClient from root like a fake singleton; do not carry a token between users and do not lose the just created session when building a screen.
- Remove the demo code hint from a real sign-in. Make sure errors and unsupported account functions are explained rather than imitating success.

**Done when:** decks and cards created through Avalonia exist after closing and signing in again; grading and undo change real history; repeated sign-in and sign-out do not mix accounts. Temporary API unavailability gives a clear retry, not an empty dictionary.

**Check:** DI and session lifetime tests, existing AccountClient tests and a manual path through a real API. Integration tests use SQL Server only in Testcontainers; ordinary manual acceptance may use the existing dev API.

### 2. Finish and check the existing text cycle

**Depends on:** 1 for final end-to-end acceptance. Presentation fixes may be done earlier.

What to check and fix if needed:

- Creating a deck and card, several translations, explanation and mnemonic, empty lines and duplicates; search, filters, loading more and editing the full content.
- Editing an existing card keeps id and history; a stale update does not overwrite another change; deletion works only after the provided confirmation.
- WeightBased stays default; one can start and finish a short session and return in 1–2 weeks without a required calendar plan.
- SM-2: four grades, due/new, new limit, local day boundary, Again return, empty queue, early practice and leaving it, undo. A break is checked with controlled time in tests without changing the user's system clock.
- One and all decks, switching the algorithm and back, editing material during an open training. Algorithm parameters are not erased; moving progress between algorithms is not promised.
- Lost server response, timeout and resend do not duplicate one review; a failed write does not reset the card. A restart keeps confirmed grades and schedule; continuing exactly the same unfinished batch is not promised.
- Close the known visual acceptance of existing specs: long text, ru/en/de, minimum size, 100–200% DPI, keyboard, effects off, visible animations. Do not widen scope with new themes.

**Done when:** there is a recorded result of every path with a real backend and found defects are fixed. Unmarked checkboxes of an old specification are first matched with checks already done, then re-checked; code is not rewritten only because of an old mark.

**Checkpoint:** a useful text core works with current WeightBased/SM-2. The new model and FSRS are not yet required for this intermediate point.

### 3. Change gestures and the meaning of a grade in a separate iteration

**Depends on:** a working base 2; concrete rules are chosen before changing code.

**Done on 2026-12-29 in Desktop:** a quick answer gives Good, Easy only explicitly ([grades](training-answer-grades.md)). Skip was not added.

- Update [training-answer-grades.md](training-answer-grades.md) and the corresponding [decisions](../docs/decisions.md) line: the current maximum grade was a deliberate decision, the new direction is accepted but the concrete replacement not yet chosen.
- Make a table "action × before/after revealing × algorithm → grade or skip". Check one meaning of button, gesture and key. The research recommends Good for ordinary success and an explicit Easy; an option to decide, not an approved detail.
- Decide whether Skip without a review is needed and how the user tells it from "did not remember" and deletion. Do not force typing in the simple scenario.
- Update help, accessible labels, translations, models and tests. Reveal and playing a sample write no review by themselves; undo stays available.

**Done when:** the chosen table is implemented and checked on both algorithms; from every action it is clear which fact goes into history. This improvement ships apart from replacing the scheduler.

### 4. Introduce a minimal learning target and extend history

**Depends on:** agreed observations in 3; done before migrating to FSRS and before audio cards.

- Prepare a focused specification: which target an existing card represents, how it relates to sense, question and algorithm state. Do not build all directions, exercises or a common world dictionary at once.
- Add stable target identity and the needed content version; distinguish actual answer, help or reveal and grade source where observable. Leave legacy history legacy/unknown, do not invent its conditions.
- Move state and history of existing cards verifiably. Do not count every new example as new independent memory. Do not turn the pronunciation button into a separate learning target.
- Keep the answer transaction, ReviewId, undo and user isolation. For a future larger snapshot check the current limit of `TrainingReviews.PreviousState` (400 characters), do not raise or change it blindly.
- For wire and SQL keep additive `/api/v1` or a separate `/api/v2` on breaking changes, former enum values, OpenAPI/SDK and numbered migrations. New fields of old clients mean unknown/legacy, not a confirmed answer without help.

**Done when:** a new card and a migrated card pass 2–3 without loss of material and history; an old client keeps the promised compatibility; progress is ready to distinguish text and future audio skill.

**Iteration boundary:** infrastructure of targets and events, not mandatory creation of new exercises by the user.

### 5. Choose and add pronunciation

**Depends on:** the real client path of 1; the button is built into stabilized cards. Research of sources may start before 3–4, and code must not bind rigidly to WordId against the chosen model.

First a short technical check:

- Compare available local voices and server TTS or recording sources for the needed languages, quality of single words and expressions, ambiguity, speed, availability, price and reuse terms. No provider is chosen yet; names, versions and prices are checked by official sources during this work.
- Fix a starting matrix of supported languages and variants. The interface language is not the word language; a missing suitable voice is shown explicitly.
- Choose one working source for the first pass. Record the decision and the exact API and cache contract before implementing. External credentials stay on the server.

Then implementation:

- Getting a sample and reusing it by text, language or variant and chosen voice or version; editing a word does not play the old cache. The exact scheme depends on the source.
- A player and an optional button on the training card; the same path in saved word details. Voicing the translation, autoplay and new voice settings are not required for the first pass.
- Loading, ready and error states, retry and stop; moving to another card stops the old sound and a late result does not start reading the former word.
- Listening changes no weight, due date or answer counter. Interface sound and study pronunciation are controlled apart by meaning: switched-off table clicks must not silently break the sample button. The application does not change system volume to play.
- Accessible labels, keyboard and localization. With sound unavailable text study continues.

**Done when:** real samples in declared languages, words and expressions, replay, stop, card change, editing, unsupported language and source failure are checked. There is a working example in the real application, not only fake audio.

**Checkpoint:** text cards with pronunciation are ready for limited use; the kept FSRS direction and further iterations continue.

### 6. Add FSRS as one more selectable algorithm

**Depends on:** 4, good history and a checked transaction. Does not require audio cards.

- Choose a supported implementation or version, fix parameters and reference scenarios in a separate specification. Do not implement formulas from a random wiki fragment and do not promise better effectiveness automatically.
- Integrate into the existing registry and target state model. Keep WeightBased default and SM-2; the catalogue shows the real set of supported grades and conditions.
- Define cold start, same-day repeat, early practice, Again, undo, algorithm change and moving or using former history. Decide stable short relearning separately: the current client tail is not passed off as such a mechanism.
- First default parameters of the chosen version and a checkable replay; personal optimization only with enough data. Do not turn parameter training infrastructure into a mandatory large ML project.
- Check migration or dry run, forecasts, load and return to the former mode. Do not move all dates without estimating the queue first.

**Done when:** FSRS is chosen and works on real cards; scenario tests, idempotency, undo, compatibility and no loss of old state are confirmed. Quantitative learning superiority stays a hypothesis until a corresponding pilot.

### 7. Final acceptance of the text stage

**Depends on:** the chosen implemented iterations 1–6. Intermediate versions are not marked as completing functions not yet implemented.

| ID | Checked path | Acceptance condition |
| --- | --- | --- |
| T1 | Create → find → change → restart | Content and identity kept; no substitution by demo data |
| T2 | Free practice → pause → return | WeightBased available without a schedule; confirmed grades kept |
| T3 | SM-2 → Again → repeat → undo → early practice | Expected states, history and counters agree with the chosen rules |
| T4 | Buttons, gestures, keys and hints | All channels match the newly accepted table; a mistake is undone |
| T5 | New target and migration of an old card | No data lost, legacy history gets no invented attributes |
| T6 | FSRS and algorithm change | Test vectors, repeat and undo pass, former states not erased |
| T7 | Pronunciation and errors | Correct language and word, controllable playback, text works without audio |
| T8 | Lost connection and repeated write | No duplicate review or false success; retry and recovery clear |
| T9 | Sign-in, sign-out, restore | Session kept by rules, accounts not mixed |
| T10 | UI | Minimum window, DPI, long text, ru/en/de, keyboard and reduced motion checked; the owner sees the final version |

Record real results and remaining defects next to the criteria of the corresponding specs. Blocking scenario defects are fixed before marking readiness.

## What to check automatically and by hand

- After C# implementation: `dotnet build src/server/VocabularyTrainer.Api` if the server is touched; `dotnet build src/clients/windows/VocabularyTrainer.Desktop -c Release`; the whole solution build is not used. WinForms is not developed; changes in it follow separate Release rules.
- UnitTests: client session and queue, algorithms, answer interpretation and evaluator observations. Desktop.Tests: screen models, audio and control states; GUI tests for significant transitions, not every cosmetic change.
- IntegrationTests: SQL transactions, migration, history and undo, idempotency, isolation; SQL Server only in Testcontainers with Docker. Add new SQL scripts to the fixture and MigrationTests lists.
- A manual pass of the new client with a real API, restore after restart and real audio; a UI check on a physical screen is not replaced by headless snapshots. Do not change the OS clock to check breaks.
- OpenAPI/SDK and old clients are checked when the contract is touched; do not substitute passing functional tests for a check of learning effectiveness.

## What is separate from this readiness

Import, export and full offline stay postponed by existing decisions. Other exercise types, automatic AI checking, speech recognition and assessment, microtexts and background learning are not added automatically.

Readiness of the card function can be checked on a real dev API before hosting the server on the internet. Access of outside users, hosting, mail, installer and updates and public release have their own criteria in [public-launch.md](public-launch.md). They are not declared done when this plan closes. Table sounds are an existing separate styling task, no replacement of pronunciation and no reason to widen the learning model.

## Open decisions during the work

Before the corresponding implementation the following are needed: the exact gesture table, a minimal target and migration scheme, the FSRS version and the policy of initial state and early repeats. A concrete specification is written for each choice.
