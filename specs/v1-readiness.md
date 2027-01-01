# WinForms readiness for 1.0: answer undo, "Today", design

**Status:** implemented, some checks not done

**Updated:** 2026-12-25

## Problem and goal

A stray click or "I remember!" records the highest grade with no way to get the card back. The user does not see what to do today or how the session ended. New SM-2 words are not limited, a forgotten word goes to tomorrow. The training screen is overloaded, some translations are unnatural, texts are cut, the account tab looks like an admin form.

## Scope and decisions

- In scope: a "Back" button, counters for today, a session summary, a daily limit of new words, repeating a forgotten card in the same session, design fixes, translations, the "Account" tab.
- Out of scope: import and export (the user's decision), delivery and installer.
- A click on the card and "I remember!" work as before: "Back" is the protection.
- Undo is server-side: the previous algorithm state is saved with the grade. Only the last grade of a word can be undone. Several steps back stay within the current batch. Grades recorded before the migration cannot be undone.
- The new-word limit applies to SM-2 and is set on the deck (default 20, from 0 to 1000). Early practice ignores it.
- "Today" starts at the client's local midnight: it sends `dayStart` in UTC.
- English texts are the source for Russian and German.

## Scenarios and acceptance criteria

- [x] AC1. "Back" (button, ←, Ctrl+Z) returns the previous card; algorithm parameters and history are restored.
- [x] AC2. Undoing someone else's, an unknown or not the last grade is rejected and changes nothing.
- [x] AC3. SM-2 gives no more than the set number of new words a day per deck; undo returns the slot.
- [x] AC4. A forgotten SM-2 card comes back in the same batch.
- [x] AC5. Under the card "due", "new", "reviewed today" are visible.
- [x] AC6. When cards run out, a session summary shows how many were reviewed and forgotten.
- [x] AC7. Hotkeys: ↑ turn, → remember, ↓ don't remember, ← back, Del or Backspace delete; space and 1–4 work too.
- [ ] AC8. At 100–150 % buttons and texts of "My words" are not cut when there is room.
- [x] AC9. Training has no duplicate deck choice or counter, deletion is not highlighted.
- [ ] AC10. Section names match the English ones, the sign-in window has the application icon.
- [x] AC11. In the account rare actions (password, adding email) open on a button, sign-out is separate.

## Implementation plan

1. Data: migration `006_review_undo_daily_limit.sql`: `TrainingReviews.PreviousState`, `Decks.NewWordsPerDay`. Apply before the new API.
2. API (additions only, old clients work): `DELETE /api/v1/training/review/{reviewId}`; `dayStart` on `candidates` and `status`; counters in `status`; `newWordsPerDay` on decks. Update `openapi-v1.json`.
3. Client: answer history in `WordTrainerService`, repeating a forgotten card.
4. WinForms: "Back" button, status, summary, hotkeys, deck setting.
5. WinForms: design, translations, "Account" tab.

Security: the user is taken only from the token. Configuration does not change.

## Verification of the result

| Criterion | Check | Result |
| --- | --- | --- |
| AC1–AC4 | `dotnet test --project tests/VocabularyTrainer.UnitTests` (361) and `.IntegrationTests` (86, SQL Server in Docker) | Passed |
| AC5, AC6 | `dotnet test --project tests/VocabularyTrainer.WinForms.Tests` (132), window rendering | Passed |
| AC7 | Temporary script: calling `HandleShortcut` on the training page | Passed |
| AC8 | Window rendering ru and de at 125 %, normal and minimum size | Partly: 100 % and 150 % not checked |
| AC9, AC11 | Window rendering | Passed |
| AC10 | Window rendering | Partly: the sign-in window icon is taken from the exe and not checked on the built application |

The minimum window size grew from 850×500 to 960×560 and the side menu was widened: otherwise names and the translation on the card did not fit.

Checked by hand on 2026-12-25 on the deployed API (migration 006 applied): a grade and "Back" restore the word weight and history; the "My words", "Add words and decks", "Account" tabs open; the cut "Load more" button is fixed. SM-2 deck settings and undoing an SM-2 grade were not checked live. The owner checked the hotkeys, after which they were moved to the arrows (the current table is in `docs/assistant/winforms.md`).
