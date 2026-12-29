# Training answer and grades

## Goal and scope

Training retains the desktop card-table metaphor, mouse and touch gestures, and equivalent buttons. Revealing an answer never records a review. WeightBased offers Don't remember (Again) and Remember (Good); SM-2 offers Again, Hard, Good and Easy. No API, contract or schema changes.

## Behavior

- Double-click the left half of the card, or choose Flip, to reveal it. A single click on the right half sends the card to Discard. Afterward, the card can flip back without changing its review. Flip is hidden when no card is available.
- A quick answer (I remember, a tap on the right half, → before the answer, dragging to Discard before or after it) records Good in both algorithms. Easy is recorded only when chosen by name after the answer: its button or key 4. A quick movement is not evidence that a word was easy, and SM-2 would lengthen the interval for it (changed 2026-12-29, before that the quick answer recorded the highest grade). The frozen WinForms client keeps the old behavior.
- Training actions use distinct colors while retaining their text labels and disabled-state styling.
- Supported grade buttons appear after the answer. A successful grade records one review and advances; a failed review does not discard the card.
- Dragging to Discard records that grade and advances. If no supported grade is available, no review is submitted. Buttons remain available after reveal.
- The confirmation dialog shows the word in a label rather than a text input.
- Dragging to the scissors or selecting Delete word always asks for confirmation and explains that the word and history are deleted. This safety confirmation is independent of the preference for deletion in My words.
- The deck selector, first-use introduction, Help, grade hints, batch count and session review count explain the controls. Counts describe the current in-memory batch and successful reviews during the window session, not all due words.
- A visible algorithm button identifies the current card's algorithm, including when all decks are selected. Without a card it identifies the selected deck or explains that all-deck selection may mix algorithms. The button opens the themed, scrollable Help dialog, which explains the relevant algorithm, available grades, early SM-2 practice, controls and gestures. Unknown algorithms are identified without inventing their behavior.
- In the deck picker, selection, hover and keyboard focus have distinct, promptly updated visual states; the selected deck is explicitly marked.
- Empty selections offer Refresh, choosing a deck and adding a word. Refresh returns the discard pile to the deck and requests eligible cards again, without overriding the algorithm's scheduling. System animation preference is respected. Card text and buttons have accessible names.

## Verification

Desktop, 2026-12-29: view-model tests check that the quick answer and the drag record Good on SM-2, before and after reveal. The gestures were not tried by hand in a window.

Build WinForms in Release and inspect the resulting code paths. Manual checks require a signed-in account and running API: test both algorithms, mixed decks, reveal and flip back, each supported grade, discard before and after reveal, deletion and cancellation, errors, empty states, touch, keyboard, screen reader, long text and scaling. These interactive checks are not yet completed.
