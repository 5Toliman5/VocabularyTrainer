# Card and application themes

## Problem

The application and the cards had a single look, and it differed between the training and the creation tabs.

## Goal and scope

- Card themes: **Parchment** (default, `Old` in code), **Silver Ace** (`Classic`), **Blueprint**, **Royal Velvet** (`Royal`).
- Application themes: **Midnight** (default, the former dark one), **Daylight** (light), **Emerald Club** (green cloth and gold).
- The **Appearance** tab chooses both themes. A card theme applies at once; an application theme after a restart (a button on the same tab), because colours are set when controls are created.
- The choice is stored locally: `%LocalAppData%/VocabularyTrainer/preferences/card-theme.txt` and `app-theme.txt`.
- Not affected: API, database, deck colours.

## Acceptance criteria

1. A card theme applies without a restart, an application theme after a restart.
2. Both cards (training and creation) look the same in the chosen theme.
3. The choice survives a restart of the application.
4. Text is readable in every combination of themes.

## Technical plan and check

`CardStyle` holds the palettes and card drawing; `AppPalette` the application palettes, from which `UiTheme` takes colours at start; `ThemePreference` reads and writes the files.
Check: Release build of WinForms, off-screen rendering of the window for the themes, manual review.

## Check result

- `dotnet build src/clients/windows/VocabularyTrainer.WinForms -c Release` passed with no errors or warnings.
- Off-screen rendering: the Appearance, training, creation and My words tabs in the application themes; the Blueprint and Royal Velvet cards.
- Not checked by hand: clicking the themes, the restart button, dialogs and a filled word list in the light theme, animations.
