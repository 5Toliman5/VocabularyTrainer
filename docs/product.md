# Product: direction and next goal

Updated: 2026-12-29. The owner's product decisions are here. Current behaviour is described in `docs/assistant/`, scientific grounds in [research](research/README.md), criteria of particular changes in `specs/`.

## Vision

VocabularyTrainer grows into a universal tool for users with different goals, available time and desired depth of study. Universality comes from a few clear scenarios and gradual addition of capabilities. A user need not master all modes to benefit from the simplest one.

## Accepted decisions

- The basic self-study scenario: meet an unknown word or expression, write it down with a translation, then recall it with cards in free time.
- One may practise daily, weekly, every two weeks or in any other convenient rhythm. Regularity is no condition of access to cards and no reason to turn the basic mode into an obligatory plan.
- WeightBased stays the basic mode and the current default: offer hard cards more often without an obligatory schedule. The earlier research recommendation to make the interval mode default is not accepted.
- Spaced repetition is an additional, optional way of working with the same cards. Further capabilities support other goals and study styles; they must not complicate the beginner's required path.
- The first product goal is to bring the flashcard module to a complete scenario: content, management, repetition, supported algorithms and the needed auxiliary functions. Other large learning modules come after.
- The accepted order: text cards with pronunciation on a button first, then audio cards. Readiness of the first stage and remaining work are defined by the [plan](../specs/flashcards-stage-one.md).
- FSRS, changed grading gestures and a new model of learning targets are part of the planned card development and are done gradually. Particular gesture rules, the model schema and the FSRS version need separate specifications; earlier research proposals are not accepted automatically in every detail.
- "Complete" means an agreed set of checkable scenarios, not every conceivable function and algorithm. The stage boundary is refined in the [flashcard specification](../specs/flashcards-product.md).

A free rhythm does not mean that breaks do not affect memory. The application supports the person's choice; the effectiveness of a particular mode is judged with time and study conditions in mind. The interface need not split people into "simple" and "advanced": the choice is described through goal and way of studying.

## Order of development (2026-12-29)

- All non-AI functions are finished first; the owner decides about AI functions afterwards.
- The owner wants to add dictionary hints gradually: translations and meanings, forms and transcription, examples, related words and usage labels. Audio pronunciation from external sources is also chosen as a direction; coverage and rights of every file must be checked. The order and size of iterations are to be refined ([research](research/lexical-resources-product-analysis.md), [audio](research/wiktionary-audio-coverage.md)).
- Hosting the server on the internet ([specification](../specs/public-launch.md)) and clients for other platforms are planned. Whether one after another or in parallel is not decided.

Known non-AI functions that do not exist yet (the owner chooses the order):

- cards: new gestures and grades, learning targets and extended history, FSRS, audio cards ([stage plan](../specs/flashcards-stage-one.md));
- Desktop: table sounds, installer and updates;
- launch: API readiness, account deletion, server, mail, privacy policy;
- other platforms: Android, iOS, Web ([how the code is organized](assistant/architecture.md));
- later: import and export, synchronization of local data, sign-in by phone and a Telegram bot.

Pronunciation by neural voices already exists and does not count as an AI function here; neither does FSRS. This is an assumption the owner has not confirmed.

## Stages of the card module

1. **Text cards and pronunciation.** One material, free and interval practice, reliable saving and optional listening to a sample. Development of algorithms, grades and the learning model is split into checkable iterations so as not to wait for one big rewrite.
2. **Audio cards.** The question is presented by sound and the text is revealed later; rules of listening comprehension progress are defined separately.

Audio recordings from external sources are chosen as a direction; particular sources, coverage, rights and the technical option need checking. Other functions from the research, including the reverse direction, microtexts and AI checking, are not included automatically. The order of public launch, installer and offline is defined by separate specifications.
