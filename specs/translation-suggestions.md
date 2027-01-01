# Translation suggestions when adding a word

**Status:** Wiktionary deployed in the local API; a live Desktop checked on two English words, coverage not measured

**Updated:** 2026-12-30

## Problem and goal

When adding a word the user can get translation options and pick a suitable one without leaving the application. Manual input stays available. The language of the word and of the translation come from the chosen deck; both can be changed in the side panel and saved in the deck settings. Suggestions are not considered automatically correct and are not saved without the user's choice. Sources and limits are described in the [research](../docs/research/lexical-resources-product-analysis.md).

## Scope and decisions

- Desktop, adding a new card; WinForms is frozen. Editing existing cards is not affected.
- Suggestions are requested automatically after typing pauses and the client cannot turn this off (owner decision); the server setting `TranslationSuggestions:Enabled` switches the lookup off for everyone, and the API then answers 503. The user chooses the translation language separately. Neither the interface language nor the language of the word may be taken as the translation language without confirmation.
- The request works in server mode. In local mode and when the source is unavailable, manual adding works as before; user data is not sent to an external provider without the corresponding policy.
- Suggestions are based on explicit translations in the English edition of Wiktionary, in the section of the source word's language. Translation sections on subpages are also taken. For a non-English source language without translations only a direct Wikidata translation link is used; shared concepts are not presented as translations.
- Every suggestion carries in its data a link to the source article and the sense context, if given. At the user's request links and the notice about sending the word are not shown in the interface.
- First search the word in its original case; without results repeat with a lowercase first letter. This keeps the priority of proper names and finds ordinary words typed with a capital.
- Show options with available senses and origin; when the link between translation and sense is unclear, do not present it as reliable. Choosing fills the first empty translation line or adds one within the limit, without overwriting existing lines or progress.
- Wiktionary is available by the MediaWiki API; CC BY-SA / GFDL terms are described in the research. When publishing the product check separately that the terms are met for the chosen distribution, attribution without links in the card and the privacy policy. There is no caching.

## Acceptance criteria

- [ ] For a chosen deck and a non-empty word the user can choose a translation language and request suggestions; if the word language is unknown, the interface says so.
- [ ] Do not present words related by a shared concept as dictionary translations; keep the sense context and the order of options from the article.
- [ ] Found options show language, available sense context and origin; choosing fills a translation line, keeping the user's input in other lines.
- [ ] No result, unsupported pair, error and waiting have clear states; the card can be filled by hand.
- [ ] A stale response for a previous word, deck or language does not change the current draft; repeated requests are limited.
- [ ] Local mode needs no network and does not hinder adding words; old clients and cards keep working.
- [ ] Licence and attribution of the chosen provider are checked; sending user text and storage parameters are described by the privacy policy.
- [ ] Automated tests check handling of ambiguous data, no result, errors and stale responses; a real client and source are checked separately.

## Implementation plan

1. Choose and check a particular source version, access method, rights and samples of language pairs; decide how to present authorship and updates. Check privacy protection and request limits.
2. Describe the server search port and a result with language, sense and origin; place the source implementation in Infrastructure. An authorized controller and versioned contract must not change the existing adding API. Update OpenAPI and SDK by the project rules.
3. Add the client interface, server implementation and safe behaviour of local/sample mode. Handle cancellation, delays and stale responses.
4. In Desktop add an optional search action, translation language choice, an option list and available source information; localize the interface. Do not change saved cards automatically.
5. Check API, view models, local mode, compatibility and a manual scenario with a real source. Record results and limits of the check.

## Verification of the result

- Historically the server used Wikidata, including approximate candidates by shared concept; the examples below refer to that version.
- Server and Desktop built; parsing, escaping, an unsupported language, keeping typed text and dropping stale responses checked on artificial responses. UnitTests: 431 passed through the built-in xUnit runner; seven targeted Desktop tests and 25 existing deck screen tests passed. Provider errors, a wrong request, changing deck and language while waiting and fully filled translation lines checked. Standard dotnet test could not open a named pipe in the sandbox, so the built-in runner was used.
- The handler was checked separately on real Wikidata: garden → Garten, air → aire, Haus → house, мир → world; house → ru gave no result, unsupported French returns an empty list. This is no coverage estimate. A headless test passed language choice, search and choosing a result in the interface; 10 local mode tests also passed. The full Desktop set was stopped before finishing after a long run; two real API tests were marked skipped for lack of configuration. A real Desktop with a working authorized API and a visual check of the new area were not done; access limits and network must be considered at deployment.
- OpenAPI exported, SDK generated. Production privacy policy, Wikidata rate and reliability and language pair coverage must be checked before public launch.

- 2026-12-31: fallback search checked: Haus → дом and house → дом are returned marked as a guess, with less fitting results nearby. 437 UnitTests and 7 targeted Desktop tests passed; old clients are not given guessed options until they ask explicitly; full language coverage and actual deployment of the change not checked yet.
- Check of the running application: `Vulnerability` was not found; the installed API library had no fallback search. The updated handler on live Wikidata returned «уязвимость» for `Vulnerability` and «дом» among options for `house`. Five handler tests passed; the prepared API build is not yet installed in IIS for lack of write rights.
- New implementation: `Danger → опасность, угроза`, `Vulnerability → уязвимость`, `house → дом` and `danger → peligro` checked on live Wiktionary; for `Haus → house` and `мир → world` the direct Wikidata fallback was checked. `casa → en` gave no result. en, ru, de, es are supported; coverage not measured, non-standard markup may miss a translation. The local API is updated; a live Desktop showed options for `Danger` and `Blizzard`.
- 10 source handler tests and 10 Desktop suggestion tests passed; the language section, senses, subpage, case and the ban on approximate fallback were checked.
