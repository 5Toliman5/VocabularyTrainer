# Lexical resources: structure and use in VocabularyTrainer

Research of 2026-12-30. A continuation of the [source review](lexical-knowledge-base.md): what the resources contain, how to connect them and which scenarios they open without and with AI. These are options, not approved functions. The owner's priority is non-AI functions first ([product](../product.md)). Public documentation, terms and some schema files of the project were checked; dumps were not downloaded, API requests not run, coverage and cost not measured. Check licences of particular versions and provider terms separately before release.

## Short conclusion

For cards the most useful are dictionary senses, translations, forms and suitable examples. For this compare Wiktionary/Kaikki with Wikidata Lexemes on chosen language pairs; a winner cannot be picked in advance. Open English WordNet is useful as an additional network of English senses, Tatoeba as a source of sentences with separate checks of binding and rights. ConceptNet is a source of associations for experiments, not an authoritative dictionary. BabelNet may cut the work of multilingual linking but needs negotiation of a product licence; RuWordNet needs written clarification of contradictory terms.

A common base may serve both ordinary functions and future AI: the second track gets checkable context, links and limits, but no guaranteed truth. The first useful behaviour is offering options on request for a new or existing card, keeping the person's choice. Mass unnoticed rewriting of translations or progress is not needed.

| Source | Basic unit | What it gives the application | Main uncertainty |
| --- | --- | --- | --- |
| Wikidata Lexemes | Lexeme, form, sense with own IDs | Language structure, forms, identifiers and relations | Uneven coverage of needed senses and translations |
| Wiktionary / Kaikki | Extracted entry with nested senses | Translations, definitions, forms, examples, IPA and sound links | Extraction quality, link of translation to sense and CC BY-SA |
| Open English WordNet | English synset and relations | Groups of close senses and typed relations | English only, precision of matching with our senses |
| Tatoeba | Sentence and link to translation | Examples, parallel phrases, sometimes audio | Rights and quality of single objects, match with sense |
| ConceptNet | Concepts and directed relations | Associations and common facts for tasks | Noise, ambiguity and licence of the full set |
| BabelNet | Multilingual synset and relations | Potentially ready merge of senses and sources | Product licence and price, coverage of particular pairs |
| RuWordNet | Russian synset and relations | Russian sense relations and expressions | Contradictory terms and access to files |

## Structure of the sources

### Wikidata Lexemes

The [documentation](https://www.wikidata.org/wiki/Wikidata:Lexicographical_data/Documentation) describes a lexeme as a unit of a language and part of speech with lemma, statements, forms and senses. Every lexeme has an identifier `L…`, its form `L…-F…`, sense `L…-S…`. A form stores spelling and grammatical features; a sense, explanations in various languages and statements about relations. Objects may refer to common Wikidata items. Note that a sense explanation in another language is not necessarily a ready card translation; a same common item does not prove absolute interchangeability either.

Wikidata interfaces and dumps are available; a product needs a separate check of current access limits and an incremental update method. The public service is useful for reconnaissance, a controlled snapshot for reproducible import and independence from a network answer. Structured Lexeme data is published under [CC0](https://www.wikidata.org/wiki/Wikidata:Licensing); licences of linked files are checked separately.

**Without AI:** lemma search by form, showing grammatical variants, sense choice under ambiguity, links to related senses. Availability of each depends on how filled the record really is.

**With AI:** extracted forms and senses may be given to a model as bounded context for an explanation, exercise generation or candidate choice. The system must keep ID and source, let the model answer "not enough data" and check that the chosen ID is really among found options. CC0 does not mean the facts are exact.

### Wiktionary through Wiktextract / Kaikki

[Wiktextract](https://github.com/tatuylonen/wiktextract) turns Wiktionary entries into JSON Lines: one line is an object with language, part of speech, forms, `senses`, `translations`, `sounds` when present and other fields. Kaikki offers ready dumps whole and by language; they can be read as a stream. The English edition of Wiktionary has entries on many languages, but edition language, lexeme language and translation language are different attributes. All three must be chosen, not just "an English dictionary" downloaded.

A practically important detail: a translation may carry a textual sense label rather than a reliable link to a separate sense record. Matching needs checking and an uncertainty status. By the [maintainer's answer](https://github.com/tatuylonen/wiktextract/discussions/1016) sense IDs on the site are added after processing and absent from raw dumps; a stable global ID by array position cannot be assumed. Own IDs, a snapshot version and re-matching on update are needed. A missing field does not mean the source entry lacks the information: extraction and templates may err.

The parser code licence is not the content licence. Check the [Wiktionary terms](https://en.wiktionary.org/wiki/Wiktionary:Copyrights), the particular edition, dump and every media file. For CC BY-SA decide in advance the applicability of attribution and share-alike to the chosen processing, storage and distribution; feeding a model and using output also need separate analysis, not an automatic conclusion about the licence of the result.

**Without AI:** offer translations, forms, part of speech, register labels and examples; the user picks the needed sense. Do not present options without a sense link as unambiguous. IPA and a native recording may be shown with suitable rights and locale.

**With AI:** dictionary definitions and labels help propose a sense choice, adapt an explanation, create context or answer options. For a polysemous word pass only the chosen sense and labels; record source and model versions, and check generated text separately. For AI this is a context source, not proof of output correctness.

### Open English WordNet

[Open English WordNet](https://github.com/globalwordnet/english-wordnet) groups English lexical senses into synsets, sets of words and expressions close in a certain meaning. Typed relations such as hypernym and part–whole are set between synsets and senses; there are definitions and some examples. One text may belong to several synsets. A synonym relation does not promise interchangeability in every context, and a hypernym is neither translation nor synonym.

The [2026 release](https://github.com/globalwordnet/english-wordnet/releases) offers ordinary and Plus editions, XML GWN-LMF, JSON, RDF and other formats; a separate file of replaced removed IDs helps updating, but migrating our links still needs checking. It is an English resource, no ready Russian–English translator. The [licence](https://github.com/globalwordnet/english-wordnet/blob/main/LICENSE.md) is CC BY 4.0 and the terms of the original Princeton WordNet, naming both.

**Without AI:** for a chosen English sense offer similar words, hypernyms and existing examples; show relation type and sense. Do not automatically accept all synset members as a valid answer.

**With AI:** give a model a small subgraph to explain differences, pick meaningful distractors and build topical tasks. Check that the model does not turn a hypernym into a synonym, move a relation to another sense or reveal the answer in the task. Quality of matching with Kaikki/Wikidata must be measured separately.

### Tatoeba

[Tatoeba](https://tatoeba.org/en/downloads) offers sentences, their translations and related metadata; some have sound. It is a collection of user examples, not a corpus labelled with all word senses: a line with `bank` does not show which sense is meant. A sentence translation is a linked variant, not necessarily a word-for-word match. Check licences, authorship and status of sentences and audio by the particular object and dump per the [terms](https://tatoeba.org/en/terms_of_use).

**Without AI:** offer examples and translations filtered by language, exact form, length, rights and unwanted content; sense choice and editing remain separate tasks. The user may pick an example instead of getting a random one.

**With AI:** a model may propose sense labelling and difficulty, exercise adaptation or a question on an example. It can err and change meaning, so the source object, version, test manual labelling and a complaint option are needed. Before passing examples to an external provider assess licence and contract.

### ConceptNet

[ConceptNet](https://github.com/commonsense/conceptnet5) is a multilingual graph of common and lexical knowledge: nodes are words or phrases, edges have type, direction, weight and provenance. For example the relation "used for" is not "translates as". There is a JSON API and dumps; the full set is published under [CC BY-SA 4.0](https://github.com/commonsense/conceptnet5/blob/master/DATA-CREDITS.md). A node by text may mix senses, and weight is no probability of reliability.

**Without AI:** exploratory browsing of associations or manual picking of topical links; do not use unchecked as a list of synonyms or right answers.

**With AI:** ideas for contexts and associations, candidates for questions on situations of use. Filter edge type and language, show provenance, check naturalness and factual truth. Connect this source after a concrete scenario appears, not for the graph itself.

### BabelNet and RuWordNet

[BabelNet](https://babelnet.org/about) merges sources into multilingual synsets, includes encyclopedic entities and semantic relations; available as a separate resource with Java/Python APIs. It may cut our own linking work, but a synset match does not guarantee an ideal translation in a particular phrase. The [free licence](https://babelnet.org/license) is limited to research institutions and non-commercial use. For a product ask for commercial terms, rights of storage, display, offline, derived data and AI, cost and language support. Before an answer do not plan a free supply.

[RuWordNet](https://www.ruwordnet.ru/en) contains Russian synsets of nouns, verbs and adjectives, expressions included, and hypernym, part–whole, antonym and other relations. XML is to be requested from the authors. The same page states both non-commercial use and CC BY-SA 4.0; applicability to a particular version and a commercial product must be clarified in writing. With permission the scenarios mirror English WordNet for Russian senses; both resources do not become a translator merely because they are similarly built.

## Product capabilities along two tracks

| Scenario | Without AI: possible implementation | With AI later | What to check |
| --- | --- | --- | --- |
| Adding a word | Optional translation and sense options; the user confirms | Suggest a sense by context | sense precision, refusal under ambiguity, no extra steps |
| Editing a card | Show source, forms, examples and register labels | Explain differences between options | do not wipe user text and history |
| Study in context | A chosen example with translation and attribution | New examples for the chosen sense and level | naturalness, licence, answer leak |
| Vocabulary growth | Browse related words by relation type | Propose a topical set with explanations | sense and direction of relation, user choice |
| Pronunciation | Choose a permitted native recording or existing synthesis | Personalized language explanations later | locale, form, author, availability and rights |
| Practice tasks | Template tasks on confirmed data | Contextual tasks, feedback | ambiguous answers, model errors, learning value |
| Answer analysis | Check predefined variants | Explain a free answer as a proposal | false negatives, manual correction, privacy |

These ideas are no check of educational effect. For every scenario compare quality and time with plain manual input, judge usefulness and errors on the target audience; AI must not be required for the basic card.

## Fitting into the current product

Today [Words](../../src/server/VocabularyTrainer.Database/Words.sql) belong to a user and a deck and store the source word and language; [WordTranslations](../../src/server/VocabularyTrainer.Database/WordTranslations.sql) store text and type without a translation language or sense link. Editing replaces translation entries and uses a version check; deleting and recreating a word destroys history ([current contract](../assistant/training.md)). The normalized key does not suit as global identity: diacritics may distinguish words. So the first task is not a common dictionary instead of cards but optional linking, exact search and a separate candidate index.

Pronunciation already works through a server queue, local model synthesis and SQL storage ([structure and limits](../assistant/pronunciation.md)). Comparing a native recording with synthesis must consider the current resource identity, rights per file, voice and locale. The chosen Silero models have an open question of production rights; connecting a dictionary does not solve it. Listening and audio cards have their own current state and plan ([status](../status.md)).

Proposed common layer: own IDs of lexemes and senses; separate forms, translations, examples, audio and typed relations; for every statement source, version, link, licence, attribution and review status. Keep separate statements when sources disagree. Linking a personal card to a sense is optional, and user edits do not become common automatically. On a snapshot update match versions and mark doubtful changes, do not change card text or history without the user's choice. This is an architectural hypothesis, not an approved schema or migration.

Three access options: a direct external API for a small prototype within limits; import of a versioned snapshot for predictable search and control; a hybrid with a local index and updates. Desktop local mode needs a separate decision on size, licences and updates of a local subset; server search does not work without network. SQL Server and ordinary indexed tables are enough to consider for a pilot; a special graph or vector database is not justified without measurements. The existing SQLite local mode will also need a separate decision on data distribution.

For future AI: on the server, through existing architectural boundaries, search a limited candidate set, pass only needed context, record source and version and model version, check structure and ID of the answer, show proposals as proposals. Do not send personal cards, names and context to a provider without a defined policy and permission; consider deletion, cache, cost and repeated calls. Semantic search is a way to find candidates, not to establish truth or licence.

## How to choose sources in practice

1. Define studied word languages, translation languages and scenario priority. Interface and voice languages do not by themselves prove needed pairs. Also choose commercial and offline use terms.
2. Agree a stratified sample, for example 300 words and expressions per pair: frequent and rare, polysemous, forms, phrasal verbs and expressions. Use user data only with permission. Keep a control sample apart.
3. Fix dump date and hash, edition, importer version and rules. For every example independently mark by hand the needed sense, expected translation, suitability of example and recording, permitted rights. Resolve disagreements and keep cases without a clear answer.
4. Compare Wikidata, Kaikki and their combination, and for English the WordNet addition. Count separately coverage of lemmas, needed sense, translation, example and audio; precision of recommended sense and translation, share of ambiguous cases, attribution suitability, latency and cost. State denominator and confidence intervals; 300 examples is a proposal, not proven sufficiency for rare cases. Agree thresholds before measuring.
5. Make a small prototype of one user action; separately test data update, card change during processing, source withdrawal and work without network. Compare AI with the same data and a manual scenario, not only with no help.

Not checked: real examples and figures for needed language pairs, prices of BabelNet and providers, exact legal applicability of licences to a particular product, content of downloaded dumps and API behaviour under load. This document establishes no right of use and does not replace legal review.
