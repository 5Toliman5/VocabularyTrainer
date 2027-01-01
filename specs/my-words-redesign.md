# My Words: the word library

**Status:** implemented in WinForms; the client is frozen, separate acceptance items were not marked

## Clarification: fixes before release

- Choosing Custom dates opens the date fields and moves focus to the first. Changed but not applied filters are explicitly marked; the button is called Apply filters, and tags show only applied conditions.
- Search includes all entries. In the details of the chosen word, matches of the applied query are highlighted, and next to the results it is explained that a match may be in additional entries. The table keeps showing the main translation; API and data do not change.
- An empty collection and a zero filter result show different consistent messages. On a refresh error former results are marked stale, editing and deleting disabled; retry and changing conditions available.
- After editing, the previously loaded range is refreshed, selection and position restored if the word stayed in the loaded results. If the word moved or no longer matches the filter, the user gets an explicit message.
- Long values and language codes must be clear in details; the check includes the compact layout and keyboard. Interface and related requests are checked in Release, without schema or API changes.

Checked: `dotnet build src/clients/windows/VocabularyTrainer.WinForms -c Release` without errors. In the running application Custom dates opening, the unapplied filters indicator, an empty search result, mnemonic search and match highlighting, full date in the table, compact mode and opening the editor over the details dialog with cancel were checked. An isolated check with substituted clients confirmed restoring three loaded pages, the chosen word and position after saving, and marking stale results with Retry on an error. Checks with a real network error, an empty database, several DPI and writing changes to the database were not run.

Layout clarification: the card stays next to the list while the table has enough width; with content width below 800 logical pixels details open in a separate dialog. Tag and status rows take space only with corresponding content.

## Update: continuous library

The user replaces page navigation with continuous scrolling and asks for more expressive filters and animation. This section replaces the requirements below about choosing the page and its size. The server API stays paged: the client loads portions of 50 and requests the next one automatically near the end of the list. On a loading error shown entries and position are kept, Retry repeats the same portion. Changing search, filter or sort starts the selection anew. Duplicates by ID are excluded when the collection changes while browsing; offset paging does not guarantee a snapshot under parallel changes, so a new search is available for a current list.

Existing filters of deck, language and inclusive dates, reset, server sorting, editor and deletion are kept. Quick ranges of the added date are added: all time, today, last 7 and 30 days; the chosen range fills the existing fields and applies with Search. Tags of active conditions show what is really applied. The user sees the number loaded and the total found, loading and error state; keyboard control and manual retry of loading remain. A small loading animation must not hinder input, change data order or run after the form closes. Shared theme colours are used; data and API do not change.

Check: WinForms Release build; check by hand the first and later portions, quick filter changes, sorting, error and retry of loading, empty results, editing and deletion and size and DPI transitions. Check separately that there are no repeated requests at the last portion and that selection is kept on loading more. Record results after doing it.

Checked: `dotnet build src/clients/windows/VocabularyTrainer.WinForms -c Release --no-restore -m:1` passed without errors or warnings. An isolated form with demo data checked creation and width change, keeping selection, removing duplicates, automatic request of the next portion and no request after the last. The check did not connect to the API; network errors, real filters and visual DPI check remain manual.

Startup fix: instead of `SplitContainer`, whose position could become invalid on scaling and resizing, an adaptive grid is used. Form creation and a sequence of width changes of 850–2500 pixels were checked on an isolated instance without connecting to the API. The check does not replace a manual check of DPI and real data.

Continuous loading, quick dates, filter tags, loading indicator, full card panel and a separate dialog on a narrow window are implemented. Manual scenarios, including a visual check and different DPI, are not checked yet; do not consider the criteria met.

## Problem and goal

My Words is where the user finds and maintains their collection. Now it is a table with two filter rows and buttons at the bottom: useful for working with data, but search and actions are visually equal, the full card is unavailable without going to editing, and double click is not obvious. This is a judgement from code, not a result of user testing or a visual check of the running application.

The goal is to make the tab a recognizable part of the modern Train Yourself interface and a convenient library even for a large collection. Search, browsing and safe editing must be faster and clearer; existing operations and data are kept.

## Behaviour before the redesign

- The table shows word, first translation, deck, language and added date; sorting by each of these columns is done on the server. Newest first by default. Columns can be reordered.
- There is search by words and translation entries, filters by deck, language and added date range, Search/Enter and Reset. Reset also restores the default sorting.
- Server paging: now 10 entries per page; previous and next, total count and page number. After deleting the last entry of a page there is a move to an existing page.
- One selected word can be edited by button or double click, or deleted. Before editing the full card is loaded; delete confirmation depends on the user setting. Deletion also removes training history.
- Sources: `MainForm.MyWords.cs`, `MainFormPresenter.MyWords.cs`, `WordRepository.cs`, `docs/assistant/training.md`.

## Concept and scope

The tab is a calm working library, visually tied to Train Yourself by the shared dark palette `UiTheme`, typography, spacing and control states. The table's game animation is not needed here: the main elements are word content and quick actions. Do not depict invented knowledge scores, progress or repeat dates: the current list does not provide them.

```text
My words                                      [Add words]
Your collection · 128 words
[Search words and translations                ] [Search] [Filters 2] [Reset]
[All decks ▾] [All languages ▾]    Active: Added from … [×]
┌─────────────────────────────────────┬──────────────────────────┐
│ Word  ↕   Translation  Deck  …       │ Selected word            │
│ …                                   │ Word                     │
│ …                                   │ All entries              │
│                                     │ Deck · Language · Added  │
│                                     │ [Edit]          [Delete] │
└─────────────────────────────────────┴──────────────────────────┘
  1–10 of 128                         [‹] Page 1 of 13 [›]
```

The diagram shows hierarchy, not fixed sizes. On a wide form list and details stand side by side; on a narrow one details open in a separate panel or dialog without losing access to the list. Do not shrink text to unreadable and do not hide actions behind hover. Check reference sizes in logical pixels at 100%, 150% and 200% DPI, including the minimum form size. Long words and entries are fully available in details with wrapping and scrolling; the table may cut text with an ellipsis.

In scope: WinForms update, continuous scrolling, viewing the full card, more prominent search and filters, states and keyboard control. Add words opens the existing adding tab without creating a new way of writing. Bulk delete or move, import and export, tags, analytics and starting training on an arbitrary selection are out: they need separate product and technical decisions.

## Scenarios and acceptance criteria

### Search and navigation

- [ ] The search field is first and labelled; search runs by Search or Enter. Deck and language filters are available at once, added dates in an expandable Filters block. Search applies all chosen conditions at once. Date conditions are inclusive; with From > To an error is shown next to the dates, no request is sent and the former result stays visible.
- [ ] Active **applied** conditions are shown as text tags; removing a tag applies the remaining ones. Before applying, changed fields differ from applied ones so the table does not look filtered by conditions not yet sent. Reset clears fields, applied conditions and sorting, returns the first page and loads the result. Without filters Reset is available if sorting was changed.
- [ ] Search and filters apply to the whole collection available to the user on the server, not only the current page. Applying conditions or changing sort opens the first page. Existing sort fields and both directions are supported; direction is visible and available to a screen reader. Column reordering stays available.
- [ ] The bottom row shows the number loaded and the total **matches**. Near the end of the list the next portion loads automatically; a Load more button is also available. At the end no further requests are made.
- [ ] Entering the tab refreshes decks and list; applied filters and sort are kept within the session, the page returns to the first. If the chosen deck is no longer available the filter is reset with a noticeable message, then the list refreshes.

### Browsing and actions

- [ ] Selecting a row shows a separate card with the full word, all entries and their types, deck, language and added date. The list still shows the first translation. The full card loads by ID through the existing GET; while loading a loading state is shown and the previous word's content is not passed off as new. On an error retry and choosing another word are available.
- [ ] Before a selection the hint "Select a word to see details" is shown. Visible Edit and Delete refer to the selected word; the Edit button and double click open the existing editor. Details are reachable from the keyboard; choosing another word changes no data.
- [ ] On editing the full current card is loaded again and the original `dateModified` passed; the original record and the whole entries list are updated, including at least one Translation. The first Translation stays main. On `word.stale` or a missing record the user gets a clear message, the list refreshes, a repeated edit starts from fresh data; unsaved changes do not silently replace server ones.
- [ ] Delete follows the existing My Words confirmation setting. With confirmation on, the dialog names the word and warns that training history will be deleted; cancel changes nothing. A delete error keeps the entry in the list and shows the reason. After a successful edit or delete the training cache is reset, list and details refresh; if the word disappears from the current result the selection is cleared.
- [ ] Add words goes to the existing adding tab. On return new data is visible with applied filters considered.

### States, accessibility and visual quality

- [ ] Loading, loading error with Retry, an empty collection with Add words and no matches with Reset are distinct. An empty collection is determined by a separate check without filters when the filtered result is empty; an error of that check is not presented as no words.
- [ ] During a request the last successfully loaded result stays with an explicit refresh indicator; on an error it says the previous result is shown. A stale response does not replace the result of a newer request or another word's card; repeated actions start no duplicate changes.
- [ ] All elements have names for assistive technology, visible focus and a logical Tab order; rows and sorting are keyboard accessible, Enter in search applies filters. Colour is not the only sign of selection, error or sorting. Text and controls have contrast of at least 4.5:1 for normal text and 3:1 for large captions and borders of significant controls.
- [ ] At minimum width, DPI scaling and long strings search, sorting, all filters, details and actions are available without clipping or overlap; hover, focus, disabled, selected and error are also checked. Visual style uses shared colours and fonts with clear hierarchy and moderate accents.

## Implementation plan

1. Fix sizes and behaviour of wide and narrow layouts on the working form; reuse `UiTheme` and existing controls. Rebuild layout and view contract, keep column reordering and sorting.
2. In the presenter separate draft and applied filters, manage paging and loading and error states; tie responses to request version and selected ID. If needed adapt the shared busy mechanism so that a repeated request is not lost silently. Details use the existing `GetByIdAsync`, without N+1 requests for rows.
3. Reuse existing editing, deletion and training reset; handle a conflict and a vanished record. Add routing to the existing tab and focus return after dialogs.
4. API and compatibility: existing endpoints and the pageSize parameter within 1–200 are expected; contract and OpenAPI do not change. If implementation needs a server change, separately describe compatibility of old clients, `/api/v1` and legacy aliases, errors and the OpenAPI update before implementing.
5. Data and migrations: not affected. Authorization, user isolation and secrets: existing mechanisms unchanged. Search and dates keep current server semantics; do not promise search in fields the server does not search.

## Verification of the result

The WinForms Release build is checked with `DOTNET_CLI_TELEMETRY_OPTOUT=1`, `DOTNET_CLI_USE_MSBUILD_SERVER=0` and `dotnet build src/clients/windows/VocabularyTrainer.WinForms -c Release --no-restore -m:1`. When the executable is taken by a running application the build is checked in a separate `OutDir`. Visual and functional scenarios are not yet checked in a running application. On a server change also build `src/server/VocabularyTrainer.Api`. There are no automated tests in the solution.

| Criteria group | Check | Result |
| --- | --- | --- |
| Search, dates, filters, sorting and scrolling | On data from several decks check combinations, quick periods, date boundaries, Reset, sorting of each column, several portions and deleting entries. | Manual check not done |
| Details and changes | Check several entry types, switching selection under delay, double click, a conflict of two clients, deletion with both settings and history preservation on editing. | Not done |
| States and navigation | Check an empty collection, no matches, API failure and Retry, stale responses, adding a word and return. | Not done |
| Accessibility and styling | Check keyboard and screen reader, contrast, long values, minimum size and 100/150/200% DPI on a running application. | Not done |
| Build | WinForms Release build and API build if needed. | WinForms passed; API not changed |
