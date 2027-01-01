# How to teach words so that they get used: conclusions for VocabularyTrainer

Research date: 2026-12-26. Code: working tree over `develop`, HEAD `1e4e1a5`; it already had uncommitted Avalonia changes. This is a research recommendation, not an approved specification and not a description of new implemented functions.

**The product context was clarified by the owner:** the [product direction](../product.md) keeps WeightBased as basic/default for a free rhythm and SRS as an additional choice. The stages are accepted: text cards and pronunciation, then audio cards. FSRS, gesture changes and a model of learning targets are planned gradually; the [first stage plan](../../specs/flashcards-stage-one.md) sets the working order, technical details are not yet approved. The scientific results below are kept; the initial proposal to replace the default was not accepted. Other recommendations do not become backlog automatically. Rules for working with the materials are in the [research index](README.md).

## Main conclusion

The idea of VocabularyTrainer is justified as a **tool for long-term acquisition of useful vocabulary**. Spaced repetition and retrieval from memory are a good foundation. But the unit "a word with translations", one success history for the whole word and self-grading without checking the answer limit the product. The next significant step is to learn to distinguish **what a person recognizes, what they produce and what they can use**, and then check these skills over time.

Proposed product promise: "We help you remember the words and expressions you need and carry them into reading, listening comprehension and your own speech." The claim "the most effective way to learn a language" is not justified yet: neither for our application nor universally for one exercise type.

Priorities: a trustworthy learning answer → repetition and relearning → suitable senses and exercises → a manageable plan → transfer into new contexts → improving the scheduler on good data. This is an engineering and product order proposed from the materials as a whole, not an experimentally established ranking of functions.

## How the research was done and what it allows to claim

Search by English terms learning/second language acquisition, retrieval, spacing, productive/receptive vocabulary, incidental learning, corrective feedback and spaced repetition models. The basis is researchers' publications, publisher pages, author and university PDFs, ACL Anthology and algorithm developers' documentation. Dates in the bibliography are publication dates, not the erroneous "Published" of a reindexed PDF in search.

This is a targeted review for product design, **not a systematic review with exhaustive search and independent coding of studies**. 24 key sources are listed below with the actual level of access. For some works only abstracts are available: no conclusions about undisclosed procedure details were drawn from them. For Nation selected sections of a legally available university book were read, not the whole book. Buying books and bypassing access limits were not needed.

The report distinguishes:

- **Data**: the result of a particular experiment or meta-analysis under its conditions.
- **Transfer**: why the result may be useful in our scenario; transfer needs checking.
- **Proposal**: a concrete application design; even a reasonable design is not yet a proven effect of the application.

The main assumed audience is self-directed adult learners. Results of experiments with Japanese students, English words and artificial forms cannot be carried to children, all languages, scripts and learning disorders without checking. Comparing means across different meta-analyses does not replace direct comparison of methods at equal time.

## 1. What follows from research

### 1.1. Learn a language more broadly than memorizing correspondences

Nation proposes four strands: understanding meaning in reading and listening, expressing meaning in speech and writing, deliberate work on language and developing fluency on familiar material. The rough balance of time is a pedagogical frame, not an experimentally proven norm of "exactly 25%" for each person. Cards are useful inside this system. [Nation, 2007 — The Four Strands](https://www.victoria.ac.nz/__data/assets/pdf_file/0019/1626121/2007-Four-strands.pdf).

**For the product:** a full language course is not needed at once. The limits of the trainer must be marked and a link with real material built: "met in a text → analysed → repeated → recognized in another text → used". For a user aiming to read articles tasks must differ from those for work calls.

### 1.2. Trying to remember is the central learning action

In an experiment with foreign vocabulary, repeated tests after the first successful recall helped delayed recall; extra rereading of already recalled pairs gave no such benefit. This does not mean explanations and first acquaintance are unnecessary. [Karpicke & Roediger, 2008](https://pubmed.ncbi.nlm.nih.gov/18276894/).

**For the product:** for a familiar card first the question, then the attempt, then the reference and feedback. Self-produced recall may be mental, oral or written. Mandatory typing of every answer does not follow from this study: it adds time and may test spelling instead of the needed skill. "Reveal answer" must stay a separate action from "remembered".

### 1.3. Distributing practice matters more than arguing about a pretty sequence of intervals

Kim & Webb meta-analysis: 48 experiments, 3,411 participants, 98 effect sizes. Distributed practice gave a medium to large effect in L2; longer gaps were more useful than short ones on delayed tests. No statistically significant overall difference between equal and expanding intervals was found. This does not prove all schedules identical. [Kim & Webb, 2022](https://onlinelibrary.wiley.com/doi/10.1111/lang.12479).

**For the product:** above all a reliable schedule, the user coming back and a right answer. The formula "1–3–7–14" is no scientific guarantee in itself. Random selection with a higher weight for errors does not model forgetting time.

### 1.4. Goal and memory horizon change the suitable interval

Cepeda and colleagues varied the gap before repetition and the delay of the final test up to a year. The optimal gap depended on how long one needs to remember. This is a study of facts, not a ready formula for all words. [Cepeda et al., 2008](https://pubmed.ncbi.nlm.nih.gov/19076480/).

**For the product:** distinguish long-term study and preparation for a date. In preparation mode one may practise more often, but short availability of an answer must not be turned into confidence about memory for months. An exam mode is a separate policy with a goal and date, not a hidden replacement of the standard schedule.

### 1.5. Immediate success noticeably overestimates durable knowledge

Meta-analysis of intentional vocabulary learning: 22 studies, 100 effect sizes. Mean gains on immediate tests of meaning/form were 60.1%/58.5%, on delayed ones 39.4%/25.1%. Various exercises were included, not only cards. This is not "the effectiveness percent of our application" nor a comparison of all methods at equal time. [Webb, Yanagisawa & Uchihara, 2020](https://onlinelibrary.wiley.com/doi/10.1111/modl.12671).

**For the product:** do not call a word learned after several answers in one session. Show "recalled today", "recalled after time" and the kind of skill. The number of flipped cards is an activity indicator.

### 1.6. Receptive and productive knowledge need different checks

Webb tested five aspects of word knowledge receptively and productively. At equal time reading had the advantage; when writing got the longer time it needed, it proved more effective. One cannot conclude that a sentence with every word always gives a better result per minute. [Webb, 2005](https://www.cambridge.org/core/journals/studies-in-second-language-acquisition/article/abs/receptive-and-productive-vocabulary-learning-the-effects-of-reading-and-writing-on-word-knowledge/DDF362AE7B13D1949B1CD591DA2F3414).

**For the product:** understanding `borrow` must not automatically mean being able to recall it for "to take on loan". For a speaking goal tasks of retrieving the form and using it are needed. For a reading goal more weight on understanding meaning is acceptable. Separate skill states are a useful initial model; their full independence is not proven either: transfer between skills exists and may be modelled later.

### 1.7. More repetitions of one card are not always more profitable per minute

Nakata compared 1, 3, 5 and 7 retrievals per session with 98 learners. More retrievals improved absolute results; with time counted, one retrieval gave the largest gain per unit of time. Final tests went beyond a two-week horizon. [Nakata, 2017; online 2016](https://www.cambridge.org/core/journals/studies-in-second-language-acquisition/article/abs/does-repeated-practice-make-perfect-the-effects-of-withinsession-repeated-retrieval-on-second-language-vocabulary-learning/F14BA8A576CD2563D14CEA46E35D842E).

**For the product:** limit looping on a hard card. After errors show the reference, then repeat after a gap, and with a persistent problem propose fixing the card itself. The exact number of successful answers and minutes before return are parameters to test, not a universal constant.

### 1.8. Context complements cards but does not make deliberate learning superfluous

Meta-analysis of incidental acquisition through meaningful material: 24 studies, 2,771 participants. Mean shares of target words acquired were 9–18% on immediate and 6–17% on delayed tests. The evidence base differs by material type; there are fewer delayed measurements. These percentages cannot be compared directly with results of intentional learning from another set of studies. [Webb, Uchihara & Yanagisawa, 2023](https://www.cambridge.org/core/journals/language-teaching/article/how-effective-is-second-language-incidental-vocabulary-learning-a-metaanalysis/E38E3468FD2090B1FA3051051DE8E70C).

**For the product:** combine short targeted work and meetings in meaningful material. The source sentence helps analyse meaning; a new sentence helps check transfer. Do not automatically count a word guessed from the plot as independent recall.

### 1.9. Vocabulary size matters for reading, but there is no magic threshold

Schmitt, Jiang & Grabe studied 661 participants from eight countries. The relation between text coverage by known vocabulary and comprehension was relatively linear; no sharp threshold was found. For academic texts 98% proved more reasonable as a coverage target than 95%. This is no guarantee of comprehension, no universal figure for listening and no requirement to know all senses of each word. [Schmitt et al., 2011](https://onlinelibrary.wiley.com/doi/10.1111/j.1540-4781.2011.01146.x).

**For the product:** judge word usefulness by the user's materials. Coverage is the share of occurrences in a particular text; do not mix it with the number of distinct lemmas or word families. A forecast must show uncertainty, especially for polysemy and unknown forms.

### 1.10. Semantic sets need care

In a study by Nakata & Suzuki, 133 participants, 48 pairs: no statistically significant difference in overall results between related and unrelated words, but related words caused more interference errors. Topical decks cannot be declared always harmful. [Nakata & Suzuki, 2019; online 2018](https://www.cambridge.org/core/journals/studies-in-second-language-acquisition/article/effects-of-massing-and-spacing-on-the-learning-of-semantically-related-and-unrelated-words/F58BA8D70385603B9C42E408BFCB8A10).

**For the product:** keeping a "travel" deck is fine; introducing ten new close synonyms in a row is not required. With confirmed confusion a contrast question on the difference is useful later. Randomly mixing all languages and tasks in a row is a different operation that interleaving research cannot justify automatically.

### 1.11. Number of meetings is not completeness of knowledge

Webb compared 1, 3, 7 and 10 encounters with 121 learners, measuring several aspects of knowledge. More encounters improved separate aspects; ten did not guarantee full knowledge. The study used artificial forms replacing familiar words. [Webb, 2007](https://academic.oup.com/applij/article-abstract/28/1/46/174744).

A meta-analysis of 26 correlational studies, N = 1,918, found a relation of encounter frequency and incidental acquisition of r = 0.34 with moderators. This is a correlation, not a promise of a fixed gain from the next showing. [Uchihara, Webb & Yanagisawa, 2019](https://eric.ed.gov/?id=EJ1224114).

**For the product:** neither "7 repetitions" nor "10 encounters" must become a badge of full mastery. The value of the next exercise depends on what already works and where errors happen.

### 1.12. Explicit recall and automatic use are different results

In a 2026 replication 69 Japanese students learned 48 pseudowords. Spacing improved explicit knowledge; in the semantic priming task neither scheme showed acquisition of implicit knowledge. This is a result of particular tasks and duration, not proof that cards never influence automatization. [Zheng, Nakata, Clenton & Boutorwick, 2026](https://pressto.amu.edu.pl/index.php/ssllt/article/view/49487).

**For the product:** delayed translation is a necessary but insufficient check of a broad language promise. New sentences, understandable text and audio and limited own speech are needed. Moving to a more complex scheduler will not solve transfer by itself.

### 1.13. Sound and feedback make sense as learning tasks

A meta-analysis of pronunciation teaching included 86 reports; the mean effect was large, but results depended on duration, feedback and measurement type. More controlled tests gave larger effects. It does not follow that a TTS button by itself will improve free speech. [Lee, Jang & Plonsky, 2015](https://eric.ed.gov/?id=EJ1067987).

A separate study compared producing foreign words from memory with imitating pronunciation and supported retrieval with feedback. This argues for trying an oral answer before the sample on familiar material, keeping the sample for first acquaintance and correction. [Kang, Gollan & Pashler, 2013](https://pubmed.ncbi.nlm.nih.gov/23681928/).

A meta-analysis of 15 classroom studies, N = 827, supported oral corrective feedback. It is no assessment of LLM or speech recognition accuracy. [Lyster & Saito, 2010](https://www.cambridge.org/core/journals/studies-in-second-language-acquisition/article/abs/oral-feedback-in-classroom-sla/4999EE1C8379B2BF026B148EAF373CA1).

**For the product:** first a good audio reference and listening without text; then recording and comparison and short usage tasks. An ASR transcript is no reliable pronunciation assessment. A recognition error must not automatically punish the schedule.

### 1.14. Mnemonics are useful selectively

The review by Dunlosky and colleagues rated practice testing and distributed practice highly for generality of benefit. Keyword mnemonic got a low overall utility rating because of limits of applicability and long-term data; that does not equal no benefit for particular foreign words. [Dunlosky et al., 2013](https://www.psychologicalscience.org/journals/pspi/1529100612453266/).

**For the product:** keep mnemonics as help with a particular difficulty. Do not require an image for every card. A picture on the question may help learn a concept, but if the real task has no picture, check the answer without it separately. Interface decoration and a learning illustration serve different functions.

## 2. What is already good in our application and where the model ends

This is a static audit of the read parts, not a manual check of the running application and not load testing.

| Observation | Evidence in code | Consequence |
| --- | --- | --- |
| The server owns the algorithm, rules and answer recording | [TrainingService](../../src/server/VocabularyTrainer.Application/Services/TrainingService.cs), [TrainingReviewRepository](../../src/server/VocabularyTrainer.DataAccess/Repositories/TrainingReviewRepository.cs) | Suits several clients and scheduler change without independent implementations on each device |
| There is a registry and separate algorithm state tables | [IWordTrainingAlgorithm](../../src/server/VocabularyTrainer.Domain/Services/IWordTrainingAlgorithm.cs), WordSm2Params (removed), [WordWeightBasedParams](../../src/server/VocabularyTrainer.Domain/Entities/WordWeightBasedParams.cs) | FSRS can be added along the existing direction; the overall architecture need not be rewritten |
| Answer and state are written transactionally, a repeated request has a ReviewId | [ApplyOnceAsync](../../src/server/VocabularyTrainer.DataAccess/Repositories/TrainingReviewRepository.cs), [LockWordForReviewAsync](../../src/server/VocabularyTrainer.DataAccess.SqlServer/SqlServerDialect.cs) | A good base for trustworthy history; new analytics must not bypass this transaction |
| There is undo, history restores the previous state | [UndoAsync](../../src/server/VocabularyTrainer.DataAccess/Repositories/TrainingReviewRepository.cs) | A wrong gesture is fixable, but the undone record is now deleted; future analytics need explicit undo semantics |
| Progress belongs to WordId | WordSm2Params (removed), [TrainingReview](../../src/server/VocabularyTrainer.Domain/Entities/TrainingReview.cs) | Different senses, directions and answer methods get mixed |
| Word allows text up to 200 characters but does not semantically distinguish word and expression | [Word](../../src/server/VocabularyTrainer.Domain/Entities/Word.cs), [ValidationLimits](../../src/shared/Common/ValidationLimits.cs) | Phrases can already be stored as a string; one should not claim it is technically impossible now |
| There are Translation, Explanation and Mnemonic; no structured sense, example or audio | [TranslationKind](../../src/server/VocabularyTrainer.Domain/Models/TranslationKind.cs), [WordTranslation](../../src/server/VocabularyTrainer.Domain/Entities/WordTranslation.cs) | An example can be written into an explanation, but a separate learning target cannot be reliably selected by it |
| Uniqueness is user, deck, normalized text | [WordConfiguration](../../src/server/VocabularyTrainer.DataAccess/Configurations/WordConfiguration.cs) | One spelling with different senses cannot simply be added several times to the same deck; sense must live below the record |
| The default algorithm is WeightBased | [Client AlgorithmCodes](../../src/clients/shared/VocabularyTrainer.Client.Core/Models/AlgorithmCodes.cs), [Domain AlgorithmCodes](../../src/server/VocabularyTrainer.Domain/Models/AlgorithmCodes.cs) | The user's basic path includes no interval planning |
| SM-2 has due, a daily new limit, four grades and early practice | Sm2Algorithm (removed), WordSm2ParamsRepository (removed) | Keep as a working baseline; improve the limits, do not throw away |
| All decks are mixed round-robin | [TrainingService.SelectIdsAsync](../../src/server/VocabularyTrainer.Application/Services/TrainingService.cs) | There is fairness between decks, but global priority of the most urgent material is not guaranteed |
| Avalonia uses the real WordTrainerService but substituted transport and state | [AppServices](../../src/clients/windows/VocabularyTrainer.Desktop/AppServices.cs), [FakeTrainingClient](../../src/clients/app/VocabularyTrainer.SampleData/FakeClients.cs), [desktop.md](../assistant/desktop.md) | The visible study scenario can already be examined; memory results and server scheduler accuracy cannot be checked on this prototype |

### Finding A. The ordinary gesture gives the maximum grade

In `TrainingViewModel.RememberAsync` before revealing `Grades.Max()` is called, after revealing Good when available. `DiscardAsync` calls the maximum regardless of revealing. For SM-2 the maximum is Easy. This is no accidental defect against the current specification: [training-answer-grades.md](../../specs/training-answer-grades.md) sets exactly this behaviour.

**Risk:** convenience of the gesture becomes grounds for grading the answer easy. We have not measured how much users overstate grades this way. But the data does not distinguish "right with effort", "right easily" and "just decided to skip the check".

**Proposal P0:** an ordinary successful answer is Good; Easy is chosen explicitly. Before grading the person sees the reference or gets a check result. Keep a quick conscious self-review for those who want it, but mark the answer's origin. Add "skip without grade" that does not affect memory. Change by updating the existing specification, not silently.

### Finding B. WeightBased is selection, not a long-term memory model

`GetCandidateIdsAsync` takes a pool and picks at random by weight; the state holds only a weight. Equal weights are indistinguishable after a month of absence and after a minute. Even weight 0 has a positive chance of selection, which is good against full exclusion but gives no control of due date and load.

**Conclusion considering the product decision:** WeightBased stays basic/default for study at a convenient rhythm; an interval mode is offered additionally. The initial proposal to make SRS standard for new decks was not accepted by the owner. Do not attribute proven ineffectiveness to WeightBased: we have no comparative experiment. The lack of a time model remains a limit for forecasting long-term memory, but does not cancel the value of the chosen free scenario.

### Finding C. Relearning now depends on client memory

On Again SM-2 resets repetitions and sets the next date a day later. `WordTrainerService.ReviewCurrentWordAsync` appends the card to the end of the current list. A later successful answer before the date keeps the planned parameters. This does give a repeat meeting, not "nothing at all until tomorrow". However there is no separate persistent relearning state and no minimum gap. With one card left in the list the repeat may come almost at once; after closing the application the list does not survive the session.

**Proposal P0:** an explicit learning/relearning stage, the next short date on the server and a priority queue surviving a restart. An acceptable initial heuristic is return after several other tasks and available time; check concrete minutes. If tasks ran out earlier, propose finishing and coming back later. Do not keep the person in an endless loop.

### Finding D. This is a variant of SM-2, not the literal historical procedure

In the code four grades map to q = 0/3/4/5, intervals are integers, first successful steps are 1 and 6 days; EF changes before the next interval is computed. There are product rules of early practice and client repetition on Again. The historical source uses a 0–5 scale, its own rounding and same-day repeat rules. [Wozniak — SM-2](https://super-memory.org/english/ol/sm2.htm).

**Proposal:** describe the version as an adaptation, fix behaviour with scenario tests and version it. Do not "fix to the original" for historical accuracy: choose the target variant with the product in mind. Note that q=0 lowers EF by 0.8: from EF 2.5 one Again gives 1.7, a second the floor 1.3. In our code an early successful repeat does not fix EF. So diagnosing persistently hard cards is more useful than silently piling up frequent repeats.

### Finding E. There is enough data to start a replay but little for a valid explanation of results

`TrainingReview` holds WordId, DeckId, AlgorithmCode, Grade, ReviewedAt, PreviousState. This is enough for an initial reconstruction of the grade sequence. There is no algorithm or parameter version, task mode, hint use, answer reveal, active answer time or content version. So a future model could not reliably separate an independent answer from a hinted one and understand why difficulty changed sharply after editing.

**Proposal P0:** before data accumulates in bulk add minimal learning event fields and explicit unknown values for legacy answers. Raw text of the user's answer and audio recording are not needed by default. Scientific value comes above all from the event structure.

### Finding F. The Avalonia prototype deliberately simplifies the schedule

`FakeTrainingClient.Next` uses its own Hard/Good/Easy intervals multiplied by repetitions+1, not the server EF. In early practice the fake takes only future words, the server `GetEarlyIdsAsync` lists words by id regardless of date. This is expected for a prototype but affects the ability to draw conclusions.

**Proposal:** before evaluating learning on real users connect Avalonia to the API and confirm identical scenario answers. Do not duplicate the business algorithm in the UI. Studying the interface on a fake and studying memory effectiveness on a real scheduler are different checks.

## 3. Which study cycle to build

### A card must have one checkable goal

An example for an English–Russian scenario, a design illustration, not material from sources:

1. **Record:** `borrow`.
2. **Sense:** to take something temporarily with the obligation to return it.
3. **Collocation:** `borrow something from someone`.
4. **Source example:** `I borrowed a bike from my neighbour.`
5. **Receptive task:** explain the meaning of the highlighted word; neighbouring words must not fully substitute knowledge.
6. **Productive task:** "May I take your pen for a minute?" → recall the needed expression.
7. **Context check:** a new situation with a gap, testing `borrow` rather than a memorized sentence.

Do not ask "all translations, pronunciation, spelling, three senses and five collocations" with one common grade. A new sense creates a new target; a spot typo fix does not reset it. For a familiar word the user may start with a check at once, for a new one get a short explanation and sample. A mode "I know it, do not add to active study" with the option to return is needed.

### A session by time and goal

The proposed 10–15 minute scenario is an example for a pilot, not a norm:

- First a few ripe learning/relearning tasks, then current long-term repeats.
- Keep a small manageable volume of new targets if current obligations allow.
- Give every familiar target a recall attempt; after the answer, the reference and a short explanation of the specific error.
- For a small subset add a new situation or audio or a productive answer.
- At the end show the time, what was recalled after time, what needs relearning and what comes next.

The long-term scheduler answers "when is the next check", the session policy "what of the available to show within time", the exercise policy "with which question to check the target". If the user stops, the application keeps actual answers and schedule and does not count unshown cards as errors.

### Feedback by error type

| Observation | Reaction |
| --- | --- |
| No answer | Show the reference, offer short processing, queue relearning |
| Meaning right, small typo | A separate spelling mark; the decision depends on what the task teaches |
| Two senses or words confused | Explain the difference and later give a contrast task |
| Right word, wrong form or government | Record lexical success apart from the form error if the exercise allows |
| Answer after a hint | Record assisted recall; do not pass it off as independent success |
| Answer variant not foreseen by the reference | Allow accepting the answer and fixing the card; do not leave the final decision to an opaque string match |
| Repeated errors | Look at content, usefulness and load; allow suspending the target |

String comparison must be language-specific and depend on the task. Diacritics cannot all be ignored globally: somewhere it is another word or form. A hint is fine in learning but is not the same measurement as an answer without it.

## 4. Algorithms: what to choose and how to check

| Approach | What it gives | Limit | Role for us |
| --- | --- | --- | --- |
| WeightBased | Simple prioritization of hard words without dates | Does not use elapsed time | Free practice and legacy |
| Leitner / fixed intervals | A transparent cheap baseline | Coarse adaptation | Comparison and simple scenarios; not a separate required product |
| Current SM-2 | Already works, clear states, due and EF | Fixed first intervals, no target probability, own early/relearning rules | Baseline for interval practice chosen by the user |
| FSRS | Estimate of memory state, recall probability, load tuning by retention | Needs correct reviews and time; version and implementation matter | Main candidate for the next scheduler |
| HLR | A trainable memory half-life, a classic L2 example | Complex language features may not help the product | A source of approaches, no reason to build our own ML team |
| MEMORIZE / optimal control | A formal statement of the memory–frequency trade-off | Optimality depends on model and objective | A research reference point |
| Neural models | More flexible predictions on large histories | Cost, explainability, transfer and cold start | Not a priority now |

FSRS uses difficulty, stability and recall probability. In Anki the target retention defaults to 0.90, a product setting and not a scientific constant; a high target raises load substantially. Hard means a right answer with effort, Again means not remembered. For new data checked default parameters can be used, individual optimization later. [Anki documentation](https://docs.ankiweb.net/manual/deck-options).

For orientation in formula families the [FSRS authors' documentation](https://github.com/open-spaced-repetition/awesome-fsrs/wiki/The-Algorithm) was used. It holds versions up to FSRS-6; the current benchmark already describes FSRS-7. This is an example of why one cannot take a random formula fragment and call it "the latest FSRS". When implementing, choose a supported library, fix version, parameters and test vectors. A model being in a benchmark does not mean it is available in all stable clients.

The developers' benchmark compares log loss, calibration and other predictive measures on Anki histories; in the current table neural models beat FSRS under several conditions. This supports the engineering choice of a compact good candidate, not the claim "FSRS is the proven best method of language learning". Data volume does not remove the bias of audience and reviews. [SRS benchmark](https://github.com/open-spaced-repetition/srs-benchmark).

In Duolingo's work the HLR prediction improvement was separated from the user experiment. More complex lexical features caused problems with fast "decay" of individual skills; a variant without them improved user return. The daily retention mentioned there is a person returning to the platform, not the share of remembered words. [Settles & Meeder, 2016, especially §4.3–4.4](https://aclanthology.org/P16-1174.pdf).

MEMORIZE is useful for its statement: consider recall probability and the price of repeats. The study includes an observational natural experiment on Duolingo data; it is not a randomized comparison of our application with FSRS. [Tabibian et al., 2019](https://pmc.ncbi.nlm.nih.gov/articles/PMC6410796/).

**Recommendation:** do not write our own "forgetting neural network" now. Fix data and cycle, then connect FSRS as a replaceable versioned candidate. Treat an initial target retention of about 0.90 as a pilot setting and explain its trade-off. Do not require forgetting before each repeat and do not promise an exact personal probability without a calibration check.

### Check before enabling a new scheduler

1. Scenarios: a new target; Again/Hard/Good/Easy; short and long gaps; skipped days; early practice; time zone change; undo; request repeat; algorithm change; content editing.
2. Replay: chronological history, training only on the past, later events are the test. No random row splits letting a user's future into training.
3. For cold start hold out whole users separately; compare on the same event set and grade interpretation. Do not substitute unknown, assisted or legacy events with "clean" right answers.
4. Measure log loss, Brier score, calibration by groups, practical cost of the forecast; AUC is useful as an additional ranking measure.
5. Simulations and replay do not prove that another schedule will cause the needed learning: an alternative schedule changes the future data itself. After them a pilot with delayed measurements is needed.
6. Do not schedule thousands of overdue cards at once on migration. Keep old events, do a dry run and gradual application, have a checkable return to the former policy.

## 5. Architecture for the next stage

### Keep the modular monolith

The existing API → Application → Domain boundaries and isolated Client.Core/ApiClient suit the task. There is no reason to introduce microservices for a more scientific method. Credentials, algorithm choice, normalization, grades and rules must stay on the server. The client keeps display state, local preferences and unsynchronized actions under a future offline contract.

### Refine the domain model

A proposed development, **not current tables**:

```text
LexicalEntry (user record: word or expression)
  └─ Sense (target meaning, grammar/collocation)
      ├─ Examples / SourceReference / AudioReference
      └─ LearningTarget (user + sense + skill type)
          ├─ ExerciseVariant (concrete question/context)
          ├─ MemoryState (algorithm + version + parameterSet)
          └─ ReviewEvent (actual attempt)

DeckMembership links a record/target with organizational decks.
```

For an MVP adding Sense and LearningTarget over existing Words is enough. A global common lexicon, collaborative editing and a universal ontology of all languages are not needed now. Do not auto-generate a dozen independently scheduled cards per sense: it blows up the load. Start with the skill the goal needs; do not put sibling tasks right after each other if one reveals the other.

MemoryState must be bound to a **stable learning target**, not to every randomly generated sentence. Otherwise new contexts reset memory every time. ExerciseVariant changes the checking situation and keeps provenance; learning on a new context is separate from full transfer of meaning. Measure cross-skill transfer first; do not carry all reading success into speaking automatically.

### Split three decisions

| Component | Responsibility |
| --- | --- |
| Scheduler | The next date and updating memory state by an admissible observation |
| SessionPolicy | Selecting the available considering time, debts, new targets, language and preferences |
| ExercisePolicy / evaluator | Question format, reference, hints and answer interpretation |

Now `IWordTrainingAlgorithm` combines state access, candidate selection and applying a review. For a prototype this is fine. Further it is useful to gradually extract a pure computational core `previous state + observation + now → next state`, keeping the transaction in Application/DataAccess. Pass time and randomness explicitly for reproducibility. Do not move EF or server entities into Client.Core.

The client condition `AlgorithmCode == Sm2` for re-queueing Again is better replaced by data of the server decision or session plan. Otherwise FSRS will again require business rules in the client. Note that the API now returns a WordResponse with the whole answer: this allows hiding the answer visually but gives no server confirmation of an independent attempt. For ordinary self-review this is acceptable; for experiments the measurement origin must be marked correctly.

### Minimum of new data

| Field or group | What for |
| --- | --- |
| TargetId, SkillType, SenseId | What exactly was checked |
| ExerciseType and ContentVersion | With which question and content |
| Independent / Assisted / Exposure / Skipped; AnswerRevealed, HintUsed | Tell recall from hint and viewing |
| Outcome, Grade, GradeSource | Do not mix the fact of correctness, subjective difficulty and the checker's decision |
| ActiveResponseDuration | Load; account for pauses and unavailable window, do not turn the timer into punishment |
| OccurredAtUtc, ReceivedAtUtc, local learning day/time zone | Preparation for offline and correct daily limits; event order needs a separate policy |
| AlgorithmVersion, ParameterSetId, previous date/state | Replay, migration and audit of decisions |
| UndoOf / cancellation | Exclude wrong events from training without losing provenance |

Not all fields are required for the first change. Start with mode, hint, grade source, algorithm version and stable target identity. Do not promise millisecond precision if the interaction does not provide it. Collect useful data locally on the application server; sending study texts to external AI is a separate transparent process.

### Compatibility and migration

1. New tables and fields are added next to old ones, old enum values kept. Write a numbered SQL migration and fixture lists per project rules.
2. For an old Word create a legacy target "as trained before". If semantics are ambiguous, do not invent which skill was measured.
3. New productive and audio targets get the initial state; confidence in them is not taken whole from old SM-2.
4. New endpoints/DTOs or additive fields must keep old clients. A missing new field means unknown/legacy, not "answer without a hint". Update OpenAPI and SDK per [tools/README.md](../../tools/README.md).
5. Semantic content edits are versioned; moving or resetting memory needs a policy the user understands. The former stale update protection and keeping the record id remain useful.
6. Deduplication across decks later through membership, not by rewriting Words and losing history. Event history and a mutable memory projection do not require moving the whole application to event sourcing.

## 6. Which functions matter most

The confidence level below refers to the principle, not to a measured gain of the VocabularyTrainer function itself. Implementation sizes are relative, not a timeline promise.

| Order | Capability | Why needed | Confidence / size | How to accept |
| --- | --- | --- | --- | --- |
| P0.1 | Right grade semantics, Good on an ordinary successful action, explicit Easy, Skip | Improves the meaning of incoming data | High need of correct measurement / small | Reveal writes no review; failed recall does not go as Hard/Easy; undo and request repeat work |
| P0.2 | Server learning/relearning for the interval mode of choice | A stable full cycle instead of a client tail; WeightBased stays basic | High for spacing; check concrete steps / medium | After restart the next step is not lost; one card does not spin endlessly |
| P0.3 | Minimal learning event history | Makes later improvements checkable | Engineering necessity / medium | Assisted, independent, skipped and legacy distinguishable; algorithm reproducible |
| P1.1 | Sense + skill + independent productive check | Fixes the mismatch between "recognized" and "can say" | Strong grounds to distinguish results; check design effect / large | Understanding success does not close the productive target; no duplication of the whole vocabulary |
| P1.2 | Import and quick adding from one's own text | Cuts manual input and ties learning to needed material | Product hypothesis / medium | Preview, sense choice, source, deduplication, intake limit; import does not start all words at once |
| P1.3 | A manageable daily plan, common budget of new targets, return after a gap | Prevents unmanageable debt | Product hypothesis / medium | Total load visible across decks; after a gap the plan is explained and restored |
| P1.4 | Source and new example, short cloze and collocations | Checks more than a memorized pair | Moderate for the concrete design / medium | No answer leak in the new task; the needed sense is kept |
| P1.5 | Diagnosing hard cards and suspending | Repeating a bad wording is costly | Strong practical reason / small to medium | Accumulated errors visible, editing and pause available without deleting history |
| P2.1 | FSRS through a supported implementation | A better controlled memory and load model | Good engineering base; local gain not measured / medium to large | Version, replay, calibration, load, gradual migration |
| P2.2 | Audio reference and separate listening without text | Needed for an oral goal | Good ground to train this skill; the TTS feature itself not proven / medium | Reading success not counted as listening; words and phrases correct |
| P2.3 | Personal microtexts and controlled use | A bridge to transfer | Check by pilot / medium to large | New situations, delayed check, quality of material and feedback |
| Later | AI dialogue and automatic speech assessment | Potentially scales practice | Not proven for our scenario in this review / large | Separate quality assessment, allowed variants, price, user correction |

The daily limit is now set per deck, default 20. So "I have 20 new a day" may mean far more across several decks, and new skills multiply tasks. A common budget of time and targets is needed. The initial proposal "five new targets and about ten minutes" is acceptable as an onboarding pilot, not as a claim of optimal dose. Suspending new targets automatically can be offered with an explanation and a choice.

The current table, cards and pleasant animation may help a person come back. Their learning effect is not measured. Keep the visual identity, give a fast mode and reduced motion, and exclude decorative animation from measured active answer time. Table sounds do not replace audio of the studied language. Whether a person likes the table is checked separately from what they remember after a month.

Not priorities now: a race for card count, complex reward series, mandatory mnemonics, auto-generation of hundreds of active targets, an own memory model from scratch, all task types at once. This is a choice under limited resources, not proof that any of these is useless.

## 7. AI: where it helps and where it easily spoils learning

Proposed AI roles: a draft example for the chosen sense; situation variants to check transfer; picking a collocation or explanation; proposing to split an ambiguous card; explaining an already established error. These are design hypotheses, not a conclusion of proven LLM effectiveness from the listed works.

Quality rules: store provenance, language, chosen sense and version; do not activate a huge volume without preview; let the user fix; check naturalness, level, target skill and that the answer is not hinted. For facts and senses use dictionary and corpus resources with suitable terms of use, not the generator's confidence. Do not confuse generating a meaningful example with a reliable dictionary definition.

Architecturally: orchestration and use case in Application, provider interface in Domain or server ports, implementation in Infrastructure; the UI knows no keys, system prompts or quotas. The scheduler stays deterministic on the observation; an LLM does not assign intervals in free text. For an open answer the evaluator may report uncertainty and ask for self-check instead of automatically worsening memory.

## 8. How to measure that the application really helps

### Learning metrics

The main proposed metric: **number of useful targets recalled without a hint after a set delay, per hour of active study**. It cannot be estimated by review count alone. Explicit rules of usefulness, a baseline, a test and accounting for those who did not come to the test are needed.

Separate:

- Independent recall of sense and form after 7 and 30 days; chosen research horizons, not optimal scheduler intervals.
- Use in an unfamiliar sentence or situation; for an oral goal, separately comprehension and limited oral use.
- Total time of preparation, adding and repeating: a convenient import may also improve the result per hour.
- Memory model calibration and load: active time, debts, repeated errors, manageability of the plan.
- User return and satisfaction, apart from word retention in memory.

Do not include pure views, hinted answers and unchecked self-declared Easy in the main learning success without stating the origin. Self-review is not forbidden: some users choose it deliberately. The report must show which data supports a conclusion.

### A realistic verification programme

**Stage A: qualitative pilot.** A small group goes through the full path of adding, errors, relearning, a skipped day and return. The goal is to find wrong reading of buttons, overload and bad tasks. A small group will not prove comparative learning effectiveness.

**Stage B: system accuracy.** History invariants, scenario tests, replay and scheduler check. Fix versions, denominators and exclusions before analysis. Do not choose a metric after seeing a pretty result.

**Stage C: learning experiment.** Change one essential link: for example plain SM-2 against FSRS with the same content and cycle; or ordinary pairs against pairs with productive practice at a comparable budget. Randomizing users is preferable for session policy; within a user it is possible for balanced word groups, but transfer and mutual hints must be considered. Determine the participant number by a power calculation from pilot variance and the minimal useful effect, not an invented round number.

If a clean delayed test without repeats between learning and test is needed, some of the agreed research targets are assigned to separate test delays; this is a separate protocol, not ordinary study. Otherwise we measure the result of continuous practice, also useful but answering another question. The final test itself teaches: different delays need different comparable sets or accounting for this effect.

Account for already known words, frequency, language and level, outside contact with the material, implicit learning in a control group, missed final tests and unequal time. For open answers, a rubric described in advance and assessment of a sample by a person blind to the condition. Report uncertainty intervals; with small N treat the result as the direction of the next check.

### What would refute our hypotheses

- Productive exercises improve the result per word but lose on useful result per hour or sharply reduce regularity.
- A new scheduler has lower log loss but grows an unmanageable queue without improving delayed knowledge.
- AI exercises often allow an ambiguous answer or teach the wrong sense.
- A new context checks understanding of neighbouring words, not the target knowledge.
- Animations are liked but the user cannot use a short session.

Then change the particular decision instead of declaring users not diligent enough.

## 9. Proposed development order

This is a research proposal, refined by the decision to keep the free basic mode. The working order now is in the [first stage plan](../../specs/flashcards-stage-one.md), the boundaries in the [card scope](../../specs/flashcards-product.md). By the owner's decision text and pronunciation come first, then audio cards; FSRS, gestures and targets are introduced gradually. The historical list below explains the research logic but does not replace the plan and the current [status](../status.md).

1. **Answer cycle specification.** Update current gesture and grade semantics, define skip, assisted and independent; decide a simple relearning policy. Add a plan of collecting minimal events. Exit criterion: it is unambiguous what counts as success.
2. **Stable repeats.** Free practice by WeightBased and an additional interval mode, server learning/relearning for the latter, budget and recovery after a gap where needed. Criterion: a restart loses no state and the rhythm convenient for the user stays available.
3. **Learning target and content.** Sense/Target, reverse direction by goal, own text and import, examples and hard cards. Criterion: one record has clear separate measurements without multiplying data by hand.
4. **Connecting a new scheduler.** FSRS, version and parameters, baseline, replay, pilot. Criterion: data is fit, migration manageable, forecast and load measured.
5. **Transfer and oral vocabulary.** Audio, new situations, short microtexts and use. Criterion: a separate delayed check of the needed skill.

If the budget allows only three changes: **fix the meaning of a grade; make relearning stable; introduce a learning target and delayed measurement**. For a competitive user path cheap material input is needed alongside. FSRS makes sense but does not fix bad cards and wrong reviews.

## 10. Sources and limits of reading

"Text" means studying relevant sections of available text, not a claim of page-by-page reading of the whole publication. "Abstract" means only the available abstract and metadata were checked. The sources below differ in evidential strength: algorithm documentation does not replace a pedagogical experiment.

| № | Source | What was studied / role |
| --- | --- | --- |
| 1 | [Nation, 2007. The Four Strands](https://www.victoria.ac.nz/__data/assets/pdf_file/0019/1626121/2007-Four-strands.pdf) | University PDF: framing and abstract; pedagogical model |
| 2 | [Nation, 2014. What do you need to know to learn a foreign language?](https://www.wgtn.ac.nz/lals/media/files/2015/february/foreign-language_1125.pdf) | University book: contents, parts on goals, word cards, varied retrieval, fluency and linked skills; practical interpretation |
| 3 | [Karpicke & Roediger, 2008. The critical importance of retrieval for learning](https://pubmed.ncbi.nlm.nih.gov/18276894/) | Author abstract and experiment metadata in PubMed; repeated retrieval |
| 4 | [Kim & Webb, 2022. The Effects of Spaced Practice on Second Language Learning](https://onlinelibrary.wiley.com/doi/10.1111/lang.12479) | Publisher abstract, size, comparison types; the full-text link returned the abstract page |
| 5 | [Cepeda et al., 2008. Spacing effects in learning](https://pubmed.ncbi.nlm.nih.gov/19076480/) | Abstract and test horizon parameters; material is facts |
| 6 | [Webb et al., 2020. How Effective Are Intentional Vocabulary-Learning Activities?](https://onlinelibrary.wiley.com/doi/10.1111/modl.12671) | Publisher abstract; aggregated immediate and delayed results |
| 7 | [Webb, 2005. Receptive and Productive Vocabulary Learning](https://www.cambridge.org/core/journals/studies-in-second-language-acquisition/article/abs/receptive-and-productive-vocabulary-learning-the-effects-of-reading-and-writing-on-word-knowledge/DDF362AE7B13D1949B1CD591DA2F3414) | Abstract; difference of time and measured knowledge |
| 8 | [Nakata, 2017. Does Repeated Practice Make Perfect?](https://www.cambridge.org/core/journals/studies-in-second-language-acquisition/article/abs/does-repeated-practice-make-perfect-the-effects-of-withinsession-repeated-retrieval-on-second-language-vocabulary-learning/F14BA8A576CD2563D14CEA46E35D842E) | Publisher abstract; absolute result against result per time |
| 9 | [Webb et al., 2023. How effective is second language incidental vocabulary learning?](https://www.cambridge.org/core/journals/language-teaching/article/how-effective-is-second-language-incidental-vocabulary-learning-a-metaanalysis/E38E3468FD2090B1FA3051051DE8E70C) | Open text: results, discussion, limitations; especially the smaller number of delayed tests |
| 10 | [Schmitt, Jiang & Grabe, 2011. The Percentage of Words Known in a Text and Reading Comprehension](https://onlinelibrary.wiley.com/doi/10.1111/j.1540-4781.2011.01146.x) | Publisher abstract; coverage and no sharp threshold |
| 11 | [Nakata & Suzuki, 2019. Effects of Massing and Spacing on the Learning of Semantically Related and Unrelated Words](https://www.cambridge.org/core/journals/studies-in-second-language-acquisition/article/effects-of-massing-and-spacing-on-the-learning-of-semantically-related-and-unrelated-words/F58BA8D70385603B9C42E408BFCB8A10) | Open text available, the conclusion rests on abstract and author PDF; interference and an ambiguous overall effect |
| 12 | [Webb, 2007. The Effects of Repetition on Vocabulary Knowledge](https://academic.oup.com/applij/article-abstract/28/1/46/174744) | Publisher abstract; multidimensional knowledge, no magic number of encounters |
| 13 | [Uchihara, Webb & Yanagisawa, 2019. The Effects of Repetition on Incidental Vocabulary Learning](https://eric.ed.gov/?id=EJ1224114) | Author abstract in ERIC; correlational meta-analysis |
| 14 | [Zheng et al., 2026. Effects of spacing on the acquisition of explicit and implicit vocabulary knowledge](https://pressto.amu.edu.pl/index.php/ssllt/article/view/49487) | Publisher abstract and method details; PDF unavailable through web, so the conclusion is limited to the abstract |
| 15 | [Lee, Jang & Plonsky, 2015. The Effectiveness of Second Language Pronunciation Instruction](https://eric.ed.gov/?id=EJ1067987) | Author abstract in ERIC; pronunciation teaching and dependence on tests |
| 16 | [Kang, Gollan & Pashler, 2013. Don't just repeat after me](https://pubmed.ncbi.nlm.nih.gov/23681928/) | Author abstract in the PubMed search index; reopening the site gave a browser challenge |
| 17 | [Lyster & Saito, 2010. Oral Feedback in Classroom SLA](https://www.cambridge.org/core/journals/studies-in-second-language-acquisition/article/abs/oral-feedback-in-classroom-sla/4999EE1C8379B2BF026B148EAF373CA1) | Publisher abstract and a method fragment of the [author PDF](https://kazuyasaito.net/SSLA2010.pdf); classroom, not LLM |
| 18 | [Dunlosky et al., 2013. Improving Students’ Learning With Effective Learning Techniques](https://www.psychologicalscience.org/journals/pspi/1529100612453266/) | Authors' review and summary at the publisher; general techniques, not only L2 |
| 19 | [Wozniak. Algorithm SM-2](https://super-memory.org/english/ol/sm2.htm) | The full short author procedure; historical specification of a heuristic |
| 20 | [Anki. Deck Options / FSRS](https://docs.ankiweb.net/manual/deck-options) | FSRS, retention, grades, optimization and rescheduling sections; operating documentation |
| 21 | [Open Spaced Repetition. The Algorithm](https://github.com/open-spaced-repetition/awesome-fsrs/wiki/The-Algorithm) | Formulas, model and version differences shown in the wiki; not used as a guarantee of the latest stable version |
| 22 | [Open Spaced Repetition. SRS benchmark](https://github.com/open-spaced-repetition/srs-benchmark) | Model descriptions, tables and modes with and without same-day, metrics; developers' predictive benchmark |
| 23 | [Settles & Meeder, 2016. A Trainable Spaced Repetition Model for Language Learning](https://aclanthology.org/P16-1174.pdf) | PDF: model, evaluation and §4.3–4.4; return apart from memorization |
| 24 | [Tabibian et al., 2019. Enhancing human learning via spaced repetition optimization](https://pmc.ncbi.nlm.nih.gov/articles/PMC6410796/) | Open text: statement and abstract/significance; model optimality and natural experiment |

## 11. Artifact check and open questions

The research changes no runtime code, schema, algorithms or interface. Not done: an experiment with learners, longitudinal data collection, assessment of AI providers, a benchmark of .NET libraries, a manual pass of client/API/SQL Server, a check of animation effectiveness. Sources and working tree reflect the review date.

The accompanying interactive map of the current flow is created from `artifacts/research/language-learning/pipeline.json` by the standard `research-pipeline` builder. The `artifacts/` folder is excluded from Git: the durable result and reasons are in this report. The map serves as code navigation, not as a separate source of scientific conclusions.

Checks of 2026-12-26: builder `build ... --strict` passed (4 phases, 10 steps, 3 stores, 7 tables, 5 notes). Syntax of the embedded JavaScript, existence of 31 links to code and documents in the map, 26 local links of the report and absence of external assets were checked. Four `DocumentationTests` passed by a direct run of the already built test exe; test sources were not changed in this work. Ordinary `dotnet test` did not start in the sandbox because of registry and named pipe access. The visual check of HTML and buttons is not finished: the built-in browser could not open the loopback preview; the temporary server was stopped. Building the application was not required since only documentation changed.

For the next specification one needs to choose the primary audience and language, the main goal (reading, conversation or exam), an acceptable daily budget and a pilot method. These decisions do not hinder fixing the meaning of events and preparing a stable study cycle already now.
