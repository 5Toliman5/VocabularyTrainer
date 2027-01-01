# Modern WinForms interface

## Goal and scope

Update all desktop client screens in one minimalist style. Keep the English interface language, MVP architecture, operations, input validation, data, tooltips and keyboard control. API, contracts, token storage and database are not affected.

## Decision

- Segoe UI, dark graphite surfaces, one blue accent, separate styling of dangerous actions and readable focus and selection states.
- Side navigation with icons and captions for five sections. Switching raises the existing activation events.
- Training with a large card of original and translation, the same font, centring, wrapping and scrolling, dictionary choice and available grades.
- Forms for adding words and dictionaries, the word list, account, sign-in, registration, password recovery and word editing use a common theme and adaptive layout panels.
- The main window is resizable. PerMonitorV2 and scrolling of long content are kept. Work on two physical monitors remains a separate check.

## Acceptance criteria

1. All five sections open from side navigation, the current one is highlighted, input is kept on switching.
2. All existing fields, actions, sorting, filters, grades and sign-in methods are available; event bindings and MVP models are kept.
3. Long words and translations are fully reachable with scrolling at minimum and normal window size.
4. Main forms and dialogs are readable without overlap at 100%, 125%, 150% and 200%; check element availability programmatically and main states visually.
5. The WinForms Release build passes without errors or warnings.

## Implementation and check

A common WinForms theme, existing controls and handlers, layout based on TableLayoutPanel and FlowLayoutPanel. The card uses Segoe UI 24 pt for both fields, centres short text horizontally and vertically and shows a scrollbar on overflow. Minimum sizes scale with DPI; windows adjust to the screen work area on opening and DPI change.

Checks run on the main window and dialogs with demo data without API calls, then Release is built.

## Check result of 2026-12-22

- `dotnet build src/clients/windows/VocabularyTrainer.WinForms -c Release --no-restore --disable-build-servers -m:1` passed without errors or warnings. The final build with the last window size fix succeeded with `-o VocabularyTrainer.WinForms/bin/Release/modern-latest`, because another process used the executable of the standard output folder.
- A programmatic check with demo data confirmed that all five sections open, activation events, keeping a typed word on navigation and the Hard grade event. Wrapping and scrolling of a 200-character text and a multiline translation were checked.
- At real 125% scaling snapshots of the main sections at normal and minimum size, sign-in, registration, password recovery and both editors were reviewed. Under emulation of 100%, 125%, 150% and 200% all these screens opened, and the checked fields, buttons and tables were within their containers or a scrollable area.
- A full interactive run of operations with a server and a physical move between monitors were not done.

## Training with a deck of cards

- A stylized deck is visible left of the active card. When a new word arrives the card smoothly leaves the deck onto the work area. The front shows the original, the back the translation and further entries; the dictionary name is reachable from both sides.
- When showing the translation the card turns over after the Again grade is recorded successfully. Turning an already opened card again happens locally and records no grade. The next word button and other available grades keep their former meaning.
- During the short animation actions on the current card are temporarily unavailable. After changing tab, window size or dictionary the current card is shown. With no words the former message is shown. Long text stays available for scrolling and copying on each side.
- Check refill, turning both ways, moving to the next word, empty training, state kept on navigation and card size at the minimum window. Build WinForms Release.

**Check result:** the standard WinForms Release build succeeded (0 warnings, 0 errors). On an open form with demo data frames of drawing and turning, both card sides, blocking of actions during animation, repeated local turns with a single translation-shown event, the Hard grade and next card buttons, the empty training message, tab change during drawing and closing the form during animation were checked. Under emulation of 100%, 125%, 150% and 200% at minimum window size, card bounds and scrolling of a 200-character text on both sides were checked. An interactive run with a server and physical monitors remain separate checks.

## Dark theme

- The dark look applies by default to all windows, cards, navigation elements and editors. Backgrounds graphite, text muted light; blue accents and the danger colour keep readable contrast.
- Native Windows elements use the application dark colour mode. The palette of fields, tables, selection and animations is defined by the common WinForms theme.
- Check the main screen, both card sides, input forms, table, account, sign-in and dialogs. Pay special attention to drop-down lists, the calendar, cell editing and disabled buttons. Build Release.

**Check result:** the final Release build in `src/clients/windows/VocabularyTrainer.WinForms/bin/Release/modern-latest` passed without errors or warnings; the standard folder is taken by a running application. On open forms with demo data the Windows dark mode (including the system frame attribute), both card sides, all sections, sign-in, registration, password recovery, dictionary adding and the word editor were checked. Edited cell colours, choosing and resetting a date, the dark background of the open calendar, section switching and the turn action were checked. Under emulation of 100%, 125%, 150% and 200% all checked controls of the main form were within their containers or a scrollable area. Contrast of main text on main surfaces exceeds 11:1, accent button text 5.8:1; contrast on hover 4.6:1.

## Physical decks and deck choice

- All own WinForms captions use deck/decks. Server models, contracts and dictionary operations are kept.
- Training shows a compact horizontal card and a bulky stack with decorative backs, layered edges and shadows. The word Word on the front and the caption Deck under the stack are removed. In the bottom row deletion sits apart, left of grades and turning.
- Choosing the training scope opens a window with visual thumbnails of all available decks, names and card counts. The All decks option is kept. Colours are assigned randomly within a session and do not change on list refresh; permanent colour storage comes later.
- Drawing shows the card lifting from the top of the stack, moving and turning its face; turning uses perspective distortion and lighting change. After server-confirmed deletion the current card tears along an uneven line, the halves fly apart and vanish. The next card is requested after the animation ends.
- Check choosing and keeping the scope, list refresh, colours, grade events, deletion on success and failure, cancelling animations when leaving the tab, long text and minimum window size. Build WinForms Release.

**Check result:** WinForms Release built without errors or warnings. On a form with demo data coloured thumbnails, choice through the button and the deck image, cancelling a choice, uniqueness of the colours of six decks and their stability on list refresh, and frames of drawing, perspective turning and tearing were checked. Blocking of actions during animation, repeated local turns, choosing the next card, an empty deck and correct section activation after leaving the tab during a tear were confirmed. At minimum sizes under emulated DPI change of the main form (100%, 125%, 150%, 200%) the bounds of the card and four grade buttons, wrapping and scrolling of a 200-character original and translation were checked. A presenter check with substituted dependencies confirmed the sequence successful deletion → animation end → request of the next card, and no animation on cancel or failed deletion. A full interactive run with a server and physical monitors remain separate checks.

## Table, deck and discard pile

- Training is styled as a dark table. On the left an enlarged clickable deck with its name and the number of cards left in the currently loaded batch, in front a two-colour card with decorative edges and no captions, on the right a discard stack half hidden beyond the area edge with the number of discarded cards. The separate deck choice button is removed; choice is also available from the keyboard.
- Stack thickness decreases on drawing; when the batch is exhausted an empty place for the deck with a card outline remains. When the queue is refilled the thickness matches the new batch. The discard pile grows with every successful move to the next card. It resets when the training scope changes. A card torn on deletion is not added to it.
- After a successful grade or moving on from a revealed card the card smoothly goes to the discard pile, then a new one is requested. The delete animation is kept. Grade and move buttons are centred, deletion stays apart on the left.
- When deleting a word, training and the word list show a dialog in the application theme. The "Don't ask again" mark is saved locally for the current account only on confirmation. The confirmation can be turned back on in Account. Deleting a whole deck and account operations always require explicit confirmation in a styled dialog.
- Check choosing a deck by mouse and keyboard, real numbers of loaded and discarded cards, refill and scope change, discard and tear animation, cancelled and successful deletion, re-enabling confirmation, both sides and long text at the minimum window. Build Release.

**Check result:** standard and alternative WinForms Release builds passed without errors or warnings. On a form at 125% both card sides and the minimum window size, the empty deck place, visual and keyboard deck choice, discard animation, change of remaining and discarded counts, discard reset and a tear without growing the discard were checked. Delete confirmation, cancel with the mark set, re-enabling confirmation in Account, saving and isolating the setting by account in a test folder were checked. Demo data without API calls was used in this iteration.
