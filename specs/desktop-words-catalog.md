# Avalonia: card catalog of words

## Goal and scope

Turn "My words" into a catalog of paper cards following the prototype the owner accepted. Existing search, filters, sorting, endless loading, details and editing are kept. API, database and WinForms do not change.

## Criteria and check plan

- Rows look like paper labels; details are shown on the chosen card face with suitable ink. Themes, localizations and long entries stay readable.
- In a narrow window the list gets the room and details open as a separate panel; controls are reachable from the keyboard. Sorting and other scenarios stay available.
- Empty states, errors, retries, search over further entries, selection restore and the editor are kept.
- Check: Desktop tests and snapshots of a wide and a compact window in several themes; note unchecked real DPI and server separately.

## Owner's clarification

- The details face follows the choice on the "Appearance" tab regardless of the table lighting; when the choice changes, an already opened catalog updates. Text and control colours are readable on light and dark faces.
- In a wide window the card is wider; its height has a small minimum and grows with content. A card that does not fit in height scrolls. Compact mode and all actions are kept.
- Check: change the face after visiting the catalog, check all faces and themes, sizes of a short and a long entry, compact mode and snapshots.

## Paper decks and width

- A selected word from a deck with white cut paper or lined cards shows that deck's own face and ink; other decks use the face from "Appearance". When the word changes the styling follows its deck, in a mixed list too.
- The deck, language and date columns are narrower; the remaining width is split between word and translation. Full values of cut text stay available. A compact window keeps sorting and switching of details.
- Check: selecting words from decks of different types and changing the styling, light and night themes, snapshots of wide and compact windows, long values and availability of sorting.
- In a wide window the table starts at the left page margin and ends where it did before; the freed space on the right enlarges the card. The compact layout is kept.
- The minimum card height follows the proportions of a standard 520×350 card; with long content it grows and scrolls if it does not fit.

## Check result

The Release build of Desktop.Tests passed; a nullable warning remains in the existing LookTests. ScreenTests and ParityTests passed (18 tests): 30 combinations of table themes and faces, changing the face after opening the catalog, growth and scrolling of the card, switching compact mode. Casino and Night snapshots with light and dark faces and of a compact window were reviewed. Earlier ServerSessionTests did not start a local HttpListener in a restricted environment, so HTTP scenarios must be repeated outside it. A live window, real DPI and server are not checked.

After the paper decks fix six catalog checks and eight ScreenTests passed, including switching words of different decks, two paper faces in Casino and Night, width at 1920 px, compact layout and card growth. The corresponding snapshots were reviewed. A real server and DPI are still not checked.

After the change of width and proportions the left edge and the right side of the table at 1920 px, the proportions of an empty card, growth with a long entry and compact mode were checked; a snapshot was reviewed. Physical monitors and DPI are not checked.

## Name and the way to adding

The section is called "Card catalog": saved words are searched, browsed and edited here. The "Add words → Decks" button opens the decks page; its subtitle explains creating and setting up decks and adding words. Right click on a deck and the animation without translation are described in [desktop-decks.md](desktop-decks.md).

The button is above the right edge of the list, on the filters row; in a narrow window the filters wrap. Check: a headless test at 1920 and 1024 px confirms the position and the move to decks; a live window and DPI were not checked.
