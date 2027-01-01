# Research for the development of VocabularyTrainer

## Navigation

| Material | What to read it for |
| --- | --- |
| [Learning languages and words](language-learning.md) | 24 sources, access level, conclusions about learning, a code audit as of the research date, proposals on architecture, features and measuring effect |
| [Wiktionary recorded words](wiktionary-audio-coverage.md) | Available figures by language, recording licences and a plan to measure coverage |
| [Resources for ordinary and AI features](lexical-resources-product-analysis.md) | How sources are built, product scenarios and a comparison for a pilot |
| [Lexical knowledge base](lexical-knowledge-base.md) | Ready sources, rights, audio, the architecture of own additions and a coverage check plan |
| [Product direction](../product.md) | The vision and priorities accepted by the owner; takes priority over earlier product recommendations of the report |
| [Completing the flashcard module](../../specs/flashcards-product.md) | Accepted stages: text and pronunciation, then audio cards |
| [First stage plan](../../specs/flashcards-stage-one.md) | Audit of what remains and gradual introduction of grades, goals, pronunciation and FSRS |
| [Current training](../assistant/training.md) | What is actually implemented on the server and in the shared clients |

## How to use the results

The research report is a long-term reference. A statement about an experiment, a design conclusion, a feature proposal and an accepted product decision have different status. A link to research is no permission to change defaults, gestures, algorithms or the agreed scope automatically.

Before specific work:

1. Find the relevant section of the report and the original publication. Check that the result applies to the needed skill, audience, test delay and time budget.
2. Compare the proposal with the product direction and current behaviour. The audit in the report is a snapshot, not an always current description of the code.
3. In the specification connect the problem, the assumed mechanism of benefit, the observable behaviour and the check. Link to the needed research section; do not copy the whole bibliography.
4. Keep the check result and its limits. The benefit of spaced retrieval as a principle does not by itself confirm the size of the effect of a particular implementation.

## What to keep in the next research

- Date, question and search boundaries; link, author, year and type of work.
- What was actually available and read: abstract, some sections or full text.
- Participants, learning task, control/comparison, test delay and accounting of time, when available.
- Result and limits; distinguish correlation, experiment, review and algorithm documentation.
- The practical consequence for the application as a separate hypothesis, with a proposed check.

Original scientific results are not rewritten to suit a product position. Changed recommendations are marked explicitly; accepted decisions live in the [decision log](../decisions.md) and product documents. Auxiliary HTML maps in the ignored `artifacts/` folder are not the only place where significant results are kept.
