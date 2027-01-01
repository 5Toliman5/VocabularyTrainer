# Wiktionary pronunciation recordings: coverage and use

Research of 2026-12-30 for English (en-US and en-GB), Russian, German and Spanish, the current languages of Desktop and pronunciation. Wiktionary and Commons descriptions were checked through web search; files and dumps were not downloaded or listened to, the API and the licences of the sample were not checked programmatically. The figures below are old cached snapshots, not current statistical measurements.

## What could be established

Wiktionary links articles with audio files, many of which are on Wikimedia Commons. The English edition of Wiktionary has categories of terms with audio pronunciation for each language separately. Counters of the cached copies available to the search tool:

| Language | Pages in category | Age of the web copy when viewed | Source |
| --- | ---: | --- | --- |
| English | 77,044 | about 1.7 years | [category](https://en.wiktionary.org/wiki/Category:English_terms_with_audio_pronunciation) |
| Russian | 20,057 | about 11 months | [category](https://en.wiktionary.org/wiki/Category:Russian_terms_with_audio_pronunciation) |
| German | 268,254 | about 1.8 years | [category](https://en.wiktionary.org/wiki/Category:German_terms_with_audio_pronunciation) |
| Spanish | 5,461 | about 1.5 years | [category](https://en.wiktionary.org/wiki/Category:Spanish_terms_with_audio_pronunciation) |

This is the number of category pages in **one edition**, not the number of unique lemmas or recordings, not a coverage percentage and not the number of files suitable for a product. The counters are not synchronized; categories may contain forms, expressions, errors and different accents. They do not show how much audio is en-US, en-GB or es-ES specifically; one cannot promise a share of voiced cards from them or reliably compare today's coverage of languages. Other editions and Commons files not linked with this edition may widen the choice. An IPA transcription does not mean audio; statistics of Wikidata form audio do not equal Wiktionary coverage.

For reconnaissance four pages with the audio pronunciation category were found: [house](https://en.wiktionary.org/wiki/house), [дом](https://en.wiktionary.org/wiki/дом), [Haus](https://en.wiktionary.org/wiki/Haus), [casa](https://en.wiktionary.org/wiki/casa). The noun section of English house clearly shows separate US and UK recordings; this is a positive example, not a representative sample. The real shares of suitable variants for each language are unknown. In particular, no regional label does not prove es-ES or en-GB. Forms and homographs need separate consideration: English house as noun and verb is pronounced differently; in Russian stress and context matter.

[Wiktextract](https://github.com/tatuylonen/wiktextract) offers JSONL dumps with possible fields sounds, audio, tags and file links, and also mentions bulk audio download. This is a way to reproducible research, but tags may be missing and a link may not match the required locale; the content and operation of a particular dump were not checked here. [Lingua Libre](https://commons.wikimedia.org/wiki/Commons:Lingua_Libre/About) publishes many short recordings on Commons; the total volume of all languages cannot be taken as coverage of our words.

## May it be used in the application

In principle yes: the [Commons rules](https://commons.wikimedia.org/wiki/Commons:Reusing_content_outside_Wikimedia/licenses) describe commercial use of files under free licences, including CC BY and CC BY-SA, when the terms are met. **Every particular file** needs checking, as authors, licences and requirements differ; some files may be hosted outside Commons. Confirm the rights holder and origin by the file page and do not take the uploader as the author automatically.

A concrete example: [En-uk-house.ogg](https://commons.wikimedia.org/wiki/File:En-uk-house.ogg), a recording of British pronunciation; the page describes the authors as Association Shtooka and Judith Franck and states CC BY 3.0 US. Use requires the attribution asked for, a link to the licence and noting changes if any; recheck the current page and its full terms before release. This example does not extend to other recordings.

For CC BY-SA under adaptation check the applicability of share-alike to the result by the particular licence version and way of use. Do not conclude universally either that the whole application code becomes open or that there are no obligations besides naming the author. Playback, server caching, distribution of an offline package, format conversion and sound changes are examined separately. The legal status of dictionary metadata and recordings is also checked separately. Automatically extracted metadata may be incomplete: without a clear author or licence, put the file aside for a manual check.

For every chosen file keep the page title and URL, source, author and required form of attribution, licence and URL of its text, file date and version, hash, language or dialect, changes and check status. The interface should offer available authorship and licence information next to the audio or through a clear link. Check carrying this data into an offline package, updating and handling a deleted or disputed file. These are technical proposals, not a legal opinion.

## Use in VocabularyTrainer

Now [pronunciation](../assistant/pronunciation.md) is generated by a server queue, stored in SQL and served as WAV; Desktop has a WAV player. A possible option is to use a checked recording of the exact form and locale and keep the current TTS when there is no suitable file. That needs a separate specification and changes to the current system, including Ogg/Vorbis → a checked playback format, attribution metadata, source identifiers, cache, queue, access in local mode and selection rules. Conversion also needs a check of rights and quality. We do not claim the existing API or storage already support Commons recordings.

Priority of a native speaker recording is a hypothesis, not an accepted product decision. Quality of recordings and TTS differs; recordings may have noise, uneven loudness and voice. Do not automatically replace a suitable locale with an unconfirmed accent. A choice of source or accent may be offered in settings later, but the basic button must stay simple. The current open question of Silero commercial rights ([status](../status.md)) remains relevant for the fallback.

When working with the Wikimedia API follow the [rules on User-Agent, limits and throttling responses](https://foundation.wikimedia.org/wiki/Policy:Wikimedia_Foundation_API_Usage_Guidelines/en); for large volumes consider snapshots and caching. Searching user words through an external service also needs a separate privacy assessment. Offline use needs recordings and licences prepared in advance or local synthesis; a link to Commons does not provide that.

## How to get real percentages

1. Fix dictionary directions and product locales: en-US, en-GB, ru, de and es-ES; other Spanish variants separately if needed. Build an independent sample, for example 300 terms per language with frequent words, rare words, forms, expressions and homographs. Use user data only with permission. 300 is a working proposal, not a guarantee of sufficient accuracy; random examples like house give no estimate.
2. Fix sources and versions of the English and, if needed, other editions of Wiktionary, the Kaikki dump, date, method and hash. For every term record the presence of an article, audio links, exact match of text and language, regional label, file availability, rights holder and licence. Exclude duplicate files but keep several accents separately.
3. Calculate for each locale and word category: at least one audio found / all words; audio of the needed locale found / all words; confirmed by form and rights / all words; quality after listening / checked recordings. Count undetermined accents, errors, offline suitability and licences separately. State numerator, denominator and confidence interval; use the same English words for en-US and en-GB and do not add the two results.
4. Independently listen to a stratified sample, checking correctness of word, stress and dialect, naturalness, noise, loudness and duration; measure agreement of reviewers and resolve disagreements. For Russian and German compare benefit and cost with the current TTS. Do not use file names and absence of tags as confirmation of accent.
5. After the results decide whether to pilot one language and scenario. Weigh the cost of labelling and licence compliance against the gain in quality and coverage. Without this research mass adoption cannot be recommended or savings predicted.
