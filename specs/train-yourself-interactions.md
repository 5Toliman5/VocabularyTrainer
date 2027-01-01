# Train yourself: cards and controls

**Status:** implemented

Describes the frozen WinForms. In Desktop, since 2026-12-29 a quick answer gives Good, not Easy: [grades](training-answer-grades.md).

When a batch of cards ends, the discard pile is gathered back into the deck and the counter is reset once the next non-empty batch is loaded. The discard pile is shown as scattered cards; adding and gathering are animated. Captions are written without the word remaining. A single left click on the right half of a card moves on, a double left click on the left half turns it over. The text field adapts to its content and keeps scrolling for long text. The card shows a hand cursor, the text an I-beam; captions are high contrast. While a card is shown, a localized hint is visible under the table: a double click on the left turns the card over, a click on the right gives the highest available grade at once (Easy for SM-2), including after revealing. The first showing of the translation records no grade; a grade is saved by the chosen action. Changing the deck resets the table. The API and the data schema do not change.

Check: the WinForms Release build passed with no errors; check by hand the transition past the end of a batch, an empty result, a deck change, gestures on both sides and repeated turns. Visual scenarios need a running application and a test database.

Dragging: the card is shown over the form and follows the pointer; it can be moved right into the extended discard area or onto the scissors drawn on the table. Cards in the deck and the discard pile have the same size; the deck is fixed at the left edge of the table, the discard pile at the right, and the geometry adapts to the window size. The discard caption and counter are visible only when there are cards. The table takes more height and the central card is smaller. The actions use the same checks, grading and delete confirmation as the buttons. Releasing outside a target area returns the card; the text stays selectable in ordinary mouse use. The delete button is above the table, the lower actions are centred. Check: WinForms Release build and a manual check of the gestures, cancelling and delete confirmation in the running application.

Dragging starts from a free surface of the card; moving the mouse over a text field selects text and does nothing to the card. If saving the delete-confirmation setting fails, its previous value is kept both in the interface and in memory.

Check: WinForms.Tests, 129 tests, including the visibility of the hint in an off-screen window and the presenter working with a real SQLite database for all four SM-2 grades, Again repeat, undo and early Good that keeps the due date; LocalTests 39, UnitTests 416. The Release build of WinForms succeeded. A manual check of the hint position and gestures in a live window, and of SM-2 over several days and with several cards, remains open.
