# New client: a clear choice of the kind of card

## Problem

The choice of face looked broken: a new deck got a white slip, and "slip" and "typed sheet" stood in one row with the backs and silently overrode the face.

## What we do

- "Appearance", section "Cards", top to bottom: deck → kind of card (playing cards, paper slips, typed sheets) → example → the back of this deck and the face (shared by decks of playing cards). Back and face are shown only for playing cards.
- The example is a word of the chosen deck from three sides: back, word, translation; it changes at once. Without decks or words a sample is shown.
- The deck settings have the same choice of kind and back; the face is not chosen there, and a line says so.
- A new deck is playing cards with a red back.

Unchanged: storage (slips and sheets remain `CardBack` values), API, data, WinForms. Existing decks keep their look.

- On the night table playing cards show the same graphite face and text colour on all tabs as in training. The choice is saved and stays in effect when the theme changes.
- The "Black onyx" face is available, with separate sides for the word and the translation; the evening table uses a muted variant.

## Acceptance criteria

1. Slips and sheets hide backs and faces; returning to playing cards restores the back chosen before in the same window (otherwise the red one).
2. The example follows the deck, kind, back and face.
3. A new deck opens with playing cards.
4. The night theme shows playing cards the same way when entering, browsing and training; the face choice is saved.
5. "Black onyx" is available in the settings and readable on both sides.
6. Everything fits a 1024×660 window in four languages.

## Check

`dotnet test --project tests/VocabularyTrainer.Desktop.Tests`, snapshots with `VT_SNAPSHOTS`.
