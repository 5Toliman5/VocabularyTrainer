# Where we knowingly break the rules

Every deliberate departure from SOLID or from [architecture.md](architecture.md), with the reason and the moment to revisit. Add a row in the same change that introduces one; delete it when it is gone. A test requires the exact repository-relative path of every file over 400 lines here, so a similarly named file cannot inherit an exception.

## Frozen WinForms client

The client is frozen at 1.0.0: only compatibility fixes and moves. Splitting it would be work on code that will not grow.

| File | What is wrong |
| --- | --- |
| `src/clients/windows/VocabularyTrainer.WinForms/Features/Words/MyWordsPage.cs`, `src/clients/windows/VocabularyTrainer.WinForms/Features/Training/Table/FlashcardDeck.cs`, `src/clients/windows/VocabularyTrainer.WinForms/Features/Training/TrainingPage.cs`, `src/clients/windows/VocabularyTrainer.WinForms/Features/Decks/DecksPage.cs`, `src/clients/windows/VocabularyTrainer.WinForms/Styling/UiTheme.cs`, `src/clients/windows/VocabularyTrainer.WinForms/Features/Decks/TranslationRowsEditor.cs` | one class draws, lays out and reacts |
| `Shared/AlgorithmPresentation.cs`, `Resources/*.resx` | its own copy of what the Avalonia client has; it derives behaviour from algorithm codes |

## Long files that are still to be split

| File | Why it is like this | Split when |
| --- | --- | --- |
| `src/clients/app/VocabularyTrainer.Ui/Training/CasinoTable.cs` | one surface: input, layout and state of the table share its controls; the movements and the erasers are already apart | the next change to dragging or layout, and before the phone layout |
| `src/clients/app/VocabularyTrainer.Ui/Views/WordsView.cs`, `src/clients/app/VocabularyTrainer.Presentation/WordsViewModel.cs` | filtering, paging, editing and deleting of one list | a second screen needs a part of it |
| `src/clients/app/VocabularyTrainer.Presentation/TrainingViewModel.cs` | one state machine of a sitting; cutting it would share its fields between classes | a second training mode |
| `src/server/VocabularyTrainer.Application/Services/Auth/AuthService.cs` | every sign-in path ends in one token issue; eight dependencies | a second external provider: registration and password reset move out |
| `src/clients/app/VocabularyTrainer.Presentation/Resources/Strings.cs` | one accessor per interface text, no logic; it grows with the screens | the accessors are generated from the resx or grouped by screen |

## Design departures

| What | Why it is accepted | Revisit when |
| --- | --- | --- |
| `Look.Current`, `Art.CardFace` and `Art.BackOfDeck` are mutable statics, not injected | one window shows one theme; passing a skin through every card control buys nothing today | two windows or previews need different looks |
| A new tab or theme also adds a member to `AppPage` or `TableTheme` | view models navigate and settings are saved by these values | never, unless pages come from plugins |
| The shipped Desktop head references `SampleData` | `--sample-data` and the `--demo` measuring run use it | the app is published to a store |
| `SampleData` imitates server rules (queues, limits, schedules) | demos and screen tests run without a server; `StubApi` tests use the real client code | it starts to disagree with the server in a way that matters |
| The client keeps the chosen card back locally as well as on the server | choices made before the server stored it must not be lost | all installations have saved their backs |
| `TrainingService` asks whether an algorithm is `IScheduledTrainingAlgorithm` | early practice and counters exist only for scheduled ones; the interface is the declared capability | a third kind of algorithm appears |
