# New client: the "Typewriter" table

Problem and goal: the owner wants one more theme, where the word does not lie on a card but is typed on a sheet in an old office typewriter. The owner approved the picture of the table from a render trial (the typewriter follows a photograph of a real one, without other people's names).

## What the theme does

- The sixth table in "Appearance". The typewriter, the wire tray and the basket are painted on the table picture itself.
- The word is a sheet above the platen, in a typewriter font on the chosen card face. Letters appear one by one when the sheet is dealt or turned over.
- The chosen face and backs work as on other tables; "I remember" sends the card to the tray.
- Deleting uses a basket instead of scissors: the sheet crumples and flies into it. Dragging onto the basket and Del do the same. Under the pointer and under a dragged card the basket lights up and sways.
- The buttons are round typewriter keys.

## Card index

The "Card index" deck back works like "Cut paper": it also defines the face (a cream typed sheet, the word in black, the translation in red) and a typewriter font. The shared face stays available for other decks. It works on any table, is muted in the evening and grey at night. Letter by letter only on the table with the typewriter.

## Scope

- The sheet is dealt from the deck and turned over like a card; there is no separate "pull from under the platen" movement.
- No sounds.
- API and data are not affected; old settings are read as before.

## Acceptance criteria

1. The theme is chosen in "Appearance" and saved.
2. The sheet stands above the typewriter and does not cover the keyboard; texts are readable.
3. Without animations (Windows effects off) the text is visible in full at once; a screen reader gets the whole word at once.
4. Deleting after confirmation removes the word and shows a paper ball in the basket.
5. The other five tables do not change.
6. A deck with the "Card index" back shows a sheet on any table without blocking the choice of the shared face for other decks.

## Check

`VocabularyTrainer.Desktop.Tests` tests and snapshots (`VT_SNAPSHOTS`); the owner looks at the live window.
