# New client: the decks and word adding tab as in WinForms

## Visual match with training

- The editor and the flying card keep the proportions of the training card; long editor content scrolls. The hint is centred under the pair of arrows, the new card action is set apart on the right and uses the image of the current theme.
- The deck list panel is wider than the details panel and takes the height of the work area; the details panel is compact and holds the settings and the choice of deck languages. A language change is saved in the deck. Automatic search keeps working without a switch or a manual search button.
- The deck settings window is wider and taller; the close cross and a click on the dimmed area run the same cancelling scenario, including confirming unsaved changes.
- Check of the update: 58 Desktop tests passed, including saving both languages from the side panel, automatic suggestions, proportions and placement at 1024×660 and 1360×850, and closing the settings by the cross and by a click outside. Snapshots of the card and settings window were reviewed; Desktop built into the ordinary Release folder. Not all themes and DPI were checked in a live window.
- The next card button uses a right-pointing arrow instead of a grade mark.
- When browsing, the card flies out back up and turns over in flight along the training path; its face is a snapshot of the editor itself with the data of the opened card. On saving into a deck a snapshot of the editor with the saved content flies away. Input is unavailable until the animation ends; with animation off the editor appears at once.
- A hint under the card explains that the arrows page through existing cards for editing. To the right of the arrows, when browsing an existing card, a green plus button appears for creating a new one; the right panel does not have it.
- Check: 55 Desktop tests passed, including the flight with the back and face of the editor, paging both ways, returning to a new card and saving in two themes. Frames of back and face in flight were reviewed; Desktop built in Release. All themes and DPI were not checked in a live window.
- Details and settings of the chosen deck are to the right of the deck list; the editor stays in place. The background matches in position and scale when moving between training and decks.
- Suggestions are styled in the colours and materials of the card face; source links are not shown.
- The deck and control buttons use the same images and style as training. Forward and back are available without a discard pile; a new card returns to adding, keeping the protection of unsaved changes. A counter shows the current number and the card count.
- Moving cards between deck and editor follows the training movement; an incoming card shows the editor at once. Adding sends a card into the deck; browsing takes one at a time. Work with animation off, an empty deck, unsaved changes and a save error is kept.
- Check: 55 tests of decks, suggestions, animation and layout and 29 screen and training tests passed. The background matched by coordinates and pixels at 1024×660 and 1360×850 for casino and typewriter; at 2048×1104 deck position and size matched training. Snapshots checked, Desktop built in Release. In a live window of the chess theme both tabs, two cards with the counter, suggestions without links and the return to creation were checked; user cards were not changed. A full visual check of all DPI and themes was not done.

## Deck cards and automatic suggestions

- A card shows up to four dictionary suggestions inside itself after a typing pause, without source links. A suggestion does not change text without a choice. Used options are hidden. Choosing adds a separate line or appends to the selected line after a comma; existing entries are not replaced. Input stays available on an error and without network.
- A card keeps roughly constant proportions; long content scrolls inside. The number of translations in a new card is not limited to the former three, explanation and mnemonic are kept.
- Existing cards are paged with an animation in the spirit of training, without grading or changing progress. One can return to creation; the draft of the new card is kept. With unsaved changes the move loses no data. The editor loads the full card and saves with a version check; on a conflict it keeps what was typed.
- Check: 47 Desktop tests of decks, suggestions and editing passed, including real drag events, animation frames, the choice with unsaved changes and a version conflict. Snapshots checked at 1360×850 and 1024×660; Desktop built in Release. On the updated IIS API `/health` was checked (200), in a live Desktop two saved cards were paged and `Blizzard` and `Danger` suggestions received; card data was not changed. A full visual check of all themes and DPI was not done yet.

## Clarification: faces and the language of a new deck

- The shared face is chosen independently of deck backs. Paper backs override the face only for their deck, including the input card; choosing the shared face stays available even if training has such decks. Changing the deck keeps the draft.
- Choosing the kind of cards, back and face is described in [desktop-card-appearance.md](desktop-card-appearance.md).
- Fields, captions and buttons of the input card do not overlap the ornament and are readable on light and dark faces. Without room the content scrolls.
- The account offers an optional language of new decks. It is stored in device settings, not set at first, applied only on creation and changeable in the form; existing decks do not change.
- The Windows window opens maximized by default. Check: changing faces and decks, themes, long values, restart of settings, no language and manual change, window sizes and interface snapshots.

**Status:** implemented; the owner reported the checks complete (2026-12-29), separate items were not re-checked

**Updated:** 2026-12-26

## Problem and goal

The decks tab of the Avalonia client is poorer than the Add Words & Decks tab of WinForms 0.9.0. The owner asks to port everything that was there, with better textures and animations.

## Scope

- In scope: the decks tab, deck creation and settings dialogs, the new card editor.
- Out of scope: server, WinForms, "My words" (the word editing window does not change).

## What we port

| WinForms | New client |
| --- | --- |
| Three columns: deck list, card, chosen deck | The same; in the list and on the right, stacks with the deck back and a paper ribbon of its colour with the name |
| The editor is a card on a stack, with texture | The shared face or the special paper of the chosen deck. Standard size (520×420); from the fourth line the card grows downward, width unchanged (owner) |
| Up to 3 translations, 1 explanation, 1 mnemonic; type from the free ones; the next line is a translation first; a single translation line has no type and no delete | The same |
| Empty lines do not hinder; translation optional | The same |
| "Pin" visible with several lines; keeps lines and types, clears texts | The same |
| Enter adds; focus returns to the word field | The same |
| A pen writes word and translation, the card flies into the deck, a clean one arrives; input blocked | The same, by compositor frames; a click on the page skips the animation |
| Any deck colour (ColorDialog) | Preset colours and a custom one: a hue slider and a `#RRGGBB` code |
| Tooltips on all elements | The same texts in three languages |

## Acceptance criteria

- [ ] AC1. Limits, types, empty lines and "Pin" behave by the table (model tests).
- [ ] AC2. After adding the animation plays; with effects off the transition is instant; leaving the page does not leave it blocked.
- [ ] AC3. All themes, three languages and a 1024×660 window without cut text (snapshots).
- [ ] AC4. The owner checked the look and animation in a visible window.

## Check result

- 2026-12-26: `dotnet build src/clients/windows/VocabularyTrainer.Desktop -c Release` without warnings; client tests 48 of 48.
- AC1, AC2 (except leaving the page mid-flight): `DecksTests`; AC3: snapshots of casino, evening and a 1024×660 window in German reviewed.
- AC4 not checked. Smoothness in a visible window was not measured, Windows effects off not checked by hand.
- After the clarification 34 tests of ScreenTests, DecksTests, ParityTests and CompositionTests passed; 6 checks of ornament and flight and 20 checks of architecture and resources passed separately. Snapshots of paper and ordinary faces and a 1024×660 window reviewed. A maximized window start and the result on real DPI in a live application not checked yet.
- After porting and refining the hint, choosing face and back, visibility on deck and back change and a compact window in Russian, German and Spanish were checked; a snapshot of "Appearance" reviewed.

## Change of deck and translation rules

The last deck may be deleted after the ordinary confirmation, and a word may be created or changed without translations, including with explanations only. Non-empty entries are still checked. Server, local and demo modes and both clients must keep the same rules; an empty deck list and a card without translation must stay usable.

Check plan: service, local mode and client tests for creating and editing words without translations and deleting the last deck; build of affected clients and server. SQL Server is checked by an integration test when Docker is available.

Checked: UnitTests 416, LocalTests 39, WinForms.Tests 136, DecksTests 13; API, Desktop and WinForms Release and integration test builds succeeded. The full Desktop set was interrupted for running long; SQL Server and a live interface not checked.

## Navigation and deck actions

- A right click on any deck selects exactly it and opens the existing modal settings window at once; the settings button stays available for keyboard and without a mouse. A tooltip says so.
- When adding a word without translation the pen writes the word and lifts without moving to an empty second line; card flight and animation skip are kept.
- The "Decks" tab is for managing decks and adding words to them; the "Card catalog" for searching, browsing and changing existing words. Subtitles explain the purpose; the add button in the catalog leads to decks explicitly. Names and tooltips are localized.
- Check: a headless test of right click on an unselected deck, animation tests with and without translation, title and navigation checks; Desktop Release build. Note a live window and DPI separately.

Checked: DecksTests 16, LanguageTests 13, ScreenTests 8; Desktop Release build succeeded. A joint run of several headless groups hung, so groups ran separately. A live window and real DPI not checked.
