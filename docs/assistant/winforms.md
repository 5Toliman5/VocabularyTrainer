# WinForms client

`src/clients/windows/VocabularyTrainer.WinForms`, frozen at 0.9.0 (see [status](../status.md)). Do not resume development unless the owner asks.

## Layout

- `Program.cs`: applies the language before any text is read, builds DI, signs in (`IStartupSignIn`: stored DPAPI session or `LoginForm`), runs `MainForm`.
- `AppStart/`: DI, config, token store. `appsettings.json` holds `ApiBaseUrl` and `LogsDirectory`.
- `Features/<name>/`: one tab with its view interface, presenter and dialogs. `Features/Shell` is the window: navigation, shared deck colours, busy state, hotkey routing.
- `Styling/`, `Shared/`, `Preferences/`: cross-cutting. User preferences are files in `%LOCALAPPDATA%\VocabularyTrainer\preferences`.

MVP: each tab is a passive `UserControl`. Presenters run user actions through `ViewActionRunner` and share decks through `DeckCatalog`; presenters do not reference each other.

On Appearance, the language selector and restart action sit directly below the theme choices; the card themes scroll when they do not fit horizontally.

## Text

Never hardcode UI text: add a property to `Shared/Constants.cs` and a value to all of `Resources/Strings.resx` (en-US), `.ru.resx`, `.de.resx`. English is the source for the other two. Per-algorithm names, help and grade labels are in `Shared/AlgorithmPresentation`. Set hover hints where the control is created and keep them true to behaviour. Key symbols on buttons (arrows) are literals, not resources.

## Training screen

- `Features/Training/TrainingPage.cs`: buttons, hotkeys, today counters. `TrainingPresenter.cs`: flow. `Client.Core/Services/WordTrainerService.cs`: the batch queue, answer history for undo, requeue of a forgotten SM-2 card.
- `Table/FlashcardDeck.cs` draws the table itself. Movements are `CardMotion` values (`CardAnimation.cs`): Draw, Flip, Tear (delete), Discard, Recycle (pile back to deck), Return (pile to table), Withdraw (table to deck). Text boxes are real controls hidden while the card moves. Animations are skipped when the page is not active or Windows animation effects are off; input is ignored while one runs.
- Training actions retain their colors while a card is being processed, and the face-dependent caption remains stable until its departure finishes.
- Empty-queue and session messages appear in a separate scrollable panel on the table; showing a card or clearing the table hides it.
- Moving card faces use a reduced-resolution perspective raster, scaled smoothly during painting to keep frame costs down; stationary controls remain full resolution.
- The stationary discard pile is cached between changes; recycling draws its cards separately while they move. It retains all reviewed card colors for undo but draws only the top nine.
- Undo order matters: withdraw the current card, clear, take the card off the pile, then show it, so that the draw comes from the pile. Its return follows the discard trajectory in reverse.

Gestures: double click on the left half flips; a single click on the right half or a drag to the pile records the highest grade without reveal (intentional, see [decisions](../decisions.md)); a drag to the scissors deletes after confirmation.

| Key | Action |
| --- | --- |
| ↑, Space | Flip |
| → | Before reveal: remembered (highest grade). After: Good. No card: refresh |
| 3 | Good, after reveal |
| ↓, 1 | Again, after reveal |
| 2, 4 | Hard, Easy (SM-2) |
| ←, Ctrl+Z | Undo the last answer |
| Del, Backspace | Delete the word, with confirmation |

Keys go `MainForm.ProcessCmdKey` → `TrainingPage.HandleShortcut`; auto-repeat of these keys is swallowed. A button shows its key through `DarkButton.Shortcut`.

## Build and check

- Build in Release after any change: the owner's desktop shortcut starts `bin/Release/net10.0-windows/VocabularyTrainer.WinForms.exe`. A running app locks it; close it first.
- Tests: `dotnet test --project tests/VocabularyTrainer.WinForms.Tests` (opens windows off screen).
- To see a screen without a server, write a throwaway console project outside the repository with `AssemblyName` `VocabularyTrainer.WinForms.Tests` (grants access to internals), reference WinForms, feed `MainForm` views with fake data and save `Form.DrawToBitmap` to PNG.
- The running app talks to the owner's real data: answering a card records a review.
- The version is `<Version>` in the `.csproj`, shown at the bottom of the Account tab.
