# Technical debt

## WinForms: long phrases in training (UI-01)

- **Status**: fixed in code. Found on 2026-12-21 during the independent acceptance of the API and WinForms, scenario U03, criterion AC12.
- **Problem**: `DisplayWordTextBox` in [TrainingPage.cs](../src/clients/windows/VocabularyTrainer.WinForms/Features/Training/TrainingPage.cs) showed the training word on one line. A long valid phrase went past the edges of the field. The main window has equal `MinimumSize` and `MaximumSize`, so it cannot be enlarged.
- **Reproduction**: add the phrase `Long vocabulary word with an extended phrase` to a deck and open it on the Train yourself tab. At 100%, 125% and 150% scaling the end of the phrase is visibly cut off.
- **Fix criterion**: words and phrases up to 200 characters are fully readable on the training card, including long text at the minimum window size. Repeat U03 at 100%, 125%, 150% and 200%.
- **Fix**: multiline fields for the original and the translation with the same font, centring, line wrapping and vertical scrolling. When the card changes the text is shown from the start. Arrows scroll the text, Ctrl+↑/↓ moves focus to the reveal button or turns an already revealed card. The minimum window size is recalculated when DPI changes. During the [design update](../specs/winforms-modern-design.md) both fields got Segoe UI 24 pt, vertical centring of short text and scrolling only on overflow; they are shown on different sides of the card.
- **Check of 2026-12-22**: the WinForms build (`dotnet build src/clients/windows/VocabularyTrainer.WinForms --no-restore --disable-build-servers -m:1`) passed with no warnings or errors. On an open form at real 125% scaling and emulated 100%, 125%, 150% and 200%, confirmed: wrapping and scrolling of a 200-character line and of a multiline translation, scroll reset, matching fonts, centring and placement of all training buttons within the tab. The full interactive repeat of U03 at four scales has not been done yet.

## WinForms: physically moving between monitors

- **Status**: the check is postponed until a suitable setup is available. Scenario U04, criterion AC12.
- **Limitation**: acceptance had one monitor at 125%. Emulating three successive moves between 96 and 192 DPI in the main window, the word editor and the sign-in form succeeded. Window sizes, unsaved text and the selected tab were kept.
- **Remaining check**: repeat U04 on two physical monitors with different DPI and confirm that input is kept, nothing is distorted and controls are reachable.
