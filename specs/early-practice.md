# Early practice

Written for SM-2; the behaviour now belongs to FSRS, which [replaced it](remove-sm2.md).

## Goal
Explain an empty training queue separately from a truly empty deck. For FSRS, show the next scheduled time in local time and allow the learner to start early practice explicitly.

## Behavior
- Existing candidate route defaults to due-only. An additive includeEarly option selects future FSRS cards without affecting other algorithms. The current user's ownership and requested scope apply.
- An additive status endpoint returns the earliest scheduled FSRS date for the selected scope. Empty decks remain identified using dictionary word counts. Mixed scopes use their actual available candidates.
- Early practice loads the selected FSRS cards in pages and runs one finite snapshot, then returns to due-only mode; normal refresh does not silently start early practice. Changing scope exits early mode.
- Successful early FSRS reviews preserve scheduling parameters; Again resets the schedule normally. All reviews use the existing idempotent review transaction and history. Normal on-time FSRS updates are unchanged.
- After a successful check finds no cards and the discard pile is empty, hide Refresh. Practice now remains available for FSRS; an empty deck still offers Add word. If there are discarded cards, Refresh remains available to return them to the deck; when the next review time arrives, Refresh becomes available again even if the pile is empty. Failed checks leave Refresh available for retry.
- An older API without the new status endpoint reports an error instead of falsely presenting a date.
- WinForms shows empty-queue and session messages in a separate, scrollable status panel on the training table, not on a flashcard. Showing a new card or clearing the table hides the panel; existing practice and refresh actions remain available.

## WinForms status-panel plan
- Route status messages separately from card translations and keep the panel within the training table on resize and DPI changes.
- WinForms tests cover the message-to-card transition, long text, resizing and existing early-practice actions. `dotnet test --project tests/VocabularyTrainer.WinForms.Tests` passed (135 tests), and `dotnet build src/clients/windows/VocabularyTrainer.WinForms -c Release` succeeded. An off-screen snapshot checked the supplied message at the current DPI; other sizes and DPI remain visually unverified.

## Verification
Build API and WinForms Release and update OpenAPI. A temporary harness checked successful early reviews, early Again, on-time Good, pagination across 450 cards, finite practice and return to normal mode. Interactive API/database and WinForms checks, including ownership, empty and mixed scopes, and error handling, require running services and remain unverified.
