# A card face for every deck

## Behaviour

In Desktop the face of playing cards is chosen per deck when creating or editing it, or on the appearance page. The "Apply to all decks" button on the appearance page applies the chosen face to all decks of the current mode and makes it the initial one for new decks. Paper cards and sheets keep their own look. The night theme still shows the graphite face.

In the window for creating and editing a deck, backs and faces are two horizontal carousels of large images in one row; it has no option to apply to all decks. The mouse wheel over a carousel and the arrows move only that carousel smoothly, without scrolling the window or changing the choice. Pressing and dragging horizontally moves the carousel, which stops smoothly on release; a short click on an image changes the choice in the draft. Names and keyboard control are available. The kinds "playing cards", "slips" and "sheets" stay; with slips or sheets the choice of a playing-card back is hidden.

The choice is stored in the device settings separately for local and server mode and is not synchronized between devices. The existing shared choice stays the initial one for decks without their own. Cancelling the editor saves nothing; deleting a deck deletes its setting. The API and the database schema do not change.

## Check

- Different decks keep different faces after a restart and when switching modes; applying to all replaces the individual settings of the current mode.
- The editor of a new or existing deck saves the choice only when the deck is saved.
- Training, word and deck browsing and the preview show the face of the corresponding deck, including mixed training.
- Check with Desktop automated tests and a build; note the unperformed visual check separately.

## Results

The Desktop build and targeted headless tests passed: settings after restart, separation of modes, creating and editing, editor controls, apply to all, cards in training, decks and words, and the choice in appearance. Full Desktop run: 140 passed, two tests skipped without a live API, one checked the former shared face; after its expectation was fixed a separate rerun passed. No manual visual check was done.

Carousels: the Release Desktop build, 421 unit tests and six targeted Desktop tests passed. Checked: choosing, opening on the saved card, wheel animation and editor layout at 1360×850 and 1024×660; snapshots of both sizes were reviewed. No manual check in a running window.

Scrolling and dragging: the Release build, 421 unit tests and eight targeted Desktop tests passed. Headless checks cover the wheel inside the nested editor, including at the edge of a carousel, mouse dragging both ways without choosing and a following ordinary click; the apply-to-all action stayed on the appearance page. Touch control and a manual check in a running window were not done.
