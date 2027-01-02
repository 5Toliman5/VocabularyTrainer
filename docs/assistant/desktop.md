# Avalonia client

The app is `Presentation`, `Ui` and `SampleData` under `src/clients/app`; `src/clients/windows/VocabularyTrainer.Desktop` is its Windows head ([architecture.md](architecture.md)). Design in [desktop-client.md](../../specs/desktop-client.md), current scope in [desktop-parity.md](../../specs/desktop-parity.md). It has the WinForms functions and works against the API ([desktop-api-session.md](../../specs/desktop-api-session.md)); data in memory only with `--sample-data`.

## Run, test, measure

```powershell
dotnet run --project src/clients/windows/VocabularyTrainer.Desktop -c Release
```

- The server is `ApiBaseUrl` in `appsettings.json` next to the program (default `http://localhost:8080`); `--api <url>` overrides it. There is no fallback to sample data.
- The owner wants API changes deployed locally and Desktop changes built in Release without being asked each time. Always build Desktop to `src/clients/windows/VocabularyTrainer.Desktop/bin/Release/net10.0-windows10.0.19041.0` (the project's normal Release output). Do not stop a running Desktop process without consent; if locked files prevent the build, report the block. After the one-time administrator setup `tools/enable-local-api-deploy.ps1`, `tools/deploy-api-local.ps1` publishes and updates the existing IIS site using `app_offline.htm`, preserving `web.config` and the pool's secrets; it does not stop other sites. Check `/health` after deploying. Setup grants the current Windows user modify access to the API deployment directory and its contents; it is not needed for each deploy. If access or a migration is missing, report the block rather than claiming deployment. The older `deploy-api.ps1` is the administrator path for initial IIS setup and secrets changes.
- The Windows window starts maximized; the `--demo` measurement keeps its fixed normal size.
- The local mode is chosen on the sign-in screen or the Account page and remembered in the settings; its database is `%LOCALAPPDATA%\VocabularyTrainer\vocabulary.db`, or the folder of `--data <folder>` ([spec](../../specs/offline-mode.md)).
- `--data` isolates only the local database. For a local-mode test, also use `--settings <file>` pointing to a separate settings file containing `{"LocalMode":true}`; an absent or server-mode settings file can restore the remembered server session.
- The separate offline installer is built with `powershell -File tools/desktop-offline-installer/build.ps1` ([spec](../../specs/desktop-offline-installer.md)). Its `offline-only` marker forces local mode and disables updates; its settings use `settings.offline.json`, while the local database remains shared with the regular Desktop build.
- The visible product name is Vocabulary Trainer. The historical installer package IDs and offline installation directory remain unchanged so existing installs can be updated.
- `--sample-data` runs without a server; `--signed-out`, `--slow` and `--offline` work only with it, and the code "from the letter" is `123456`.

```powershell
dotnet test --project tests/VocabularyTrainer.Desktop.Tests
```

- `VocabularyTrainer.Desktop.exe --demo <file>` plays flips, answers, Back and a restart of the deck, writes frame intervals to the file and closes. It asks for an off-screen window, but the owner saw it over their work: ask before running it on their machine.
- The tests run one at a time: Avalonia's UI thread is process-wide, and a test running beside a headless one could take it over (an intermittent "different thread owns it" failure).
- `ServerSessionTests` run the real HTTP clients against `StubApi` on a local port: they prove the client, not the server or what SQL Server keeps.
- `LiveApiTests` run against a real API when `VT_LIVE_API`, `VT_LIVE_LOGIN` and `VT_LIVE_PASSWORD` are set; they create a deck and delete it.
- With `VT_SNAPSHOTS=<folder>` the tests save a picture of each scene there: look at it after visual changes.

## How it is built

- `IErrorLog` is supplied by the head; Desktop writes through `FileErrorLog`. Measuring runs and providers without a configured logger are silent. Transport failures are classified by `IClientFailures`, implemented by `ApiClient` or the local fallback.
- The decks screen is parts with one job each, and views and tests talk to the part: `DecksViewModel` (which deck is on the table, what must be left first), `CardEditorViewModel` (adding and browsing cards), `TranslationSuggestionsViewModel`, `DeckSettingsEditor`; they share `DeckSelection`.
- `DecksView` lays out the table and moves the card; `CardEditorView` (the card and its fields), `DeckSelectionView`, `DeckSettingsView` and `CardNavigationView` draw the rest.
- `AppServices.cs` in the head is the only place that knows where the data lives: `BuildForServer` registers `ApiClient` and a token store, `BuildLocal` registers `Client.Local`, `Build` registers `SampleData`; screens and models are the same (a test forbids them to mention the fakes).
- One account is one DI scope (`Ui/Views/AppRoot.cs`), from restoring or signing in until signing out, because `AccountClient` holds the tokens per scope. Signing out replaces the scope; nothing else may.
- `Session/DpapiTokenStore` keeps the refresh token in a file per server address ([authentication.md](authentication.md)).
- `ModeHost.cs` changes the mode by disposing the provider and building a new one with its own `AppRoot`; screens ask through `IDataSource`, which only a head with a choice registers. The local session has the Data page in place of Account (`Pages.Offered`), and a database that cannot be opened gets `LocalFailureView`. Card backs are remembered apart for each mode.
- A saved session the server cannot check stays saved and the sign-in screen offers Retry. Without a connection the table and "My words" say so and can be retried.
- The server compares the date filter as moments: `DateTo` is the last tick of the chosen day.
- `Presentation`: view models without Avalonia. `TrainingViewModel` drives the real `WordTrainerService` and asks the table for movements through `ITrainingStage`. `ActionRunner` lets one action run at a time and turns a lost server or session into messages.
- `Ui/Views/`: screens built in code; `Widgets.cs` holds the club's controls, `Pages.cs` describes every page. `ShellView` keeps one cached page per section under a bar of glass at the top, in the manner of macOS: no theme colours it, only light on the Day table and dim at night. Pages leave `ShellView.BarSpace` free for it; the table takes it off its surface, so that the cloth still runs under the bar.
- Theme, card back and language apply at once by building the views again. `Ui/Styling/Look.cs` describes each theme (colours, hint, picture tone, kind of table) and dresses the standard controls.
- A table picture is 31 MB decoded, more than Avalonia's whole video memory cache by default (28 MB), so it was sent to the video card on every frame and the pages stuttered; `App.GpuCacheBytes` raises the limit. A table shown small is decoded small (`Art.Thumbnail`). The headless tests draw in software and cannot see this.
- Texts come from `Presentation/Resources/Strings*.resx` (en, ru, de, es) through `Strings.cs`. The language is chosen on the Appearance page and applies at once ([spec](../../specs/localization.md)); a new one also goes to `AppLanguage` (stored as a number), `ShellViewModel`, the list in `AppearanceView`, the API's `RequestLanguage` and the `Messages*.resx` of Application and ApiClient.
- Decks is for creating and editing decks and adding cards; the word catalog searches and edits saved words and links back to Decks for adding. Right-clicking a deck opens its settings; the settings button offers the same action without a mouse. A card saved without a translation has no second pen stroke.
- Interface settings are in `%LOCALAPPDATA%\VocabularyTrainer.Desktop\settings.json` (`settings.sample.json` with sample data, whose deck numbers mean other decks). The default language for new decks and native language are device settings. Native language initializes the translation language for a new deck; each saved deck keeps its own language. Language selectors offer the curated `LanguageChoice` list and preserve previously saved codes outside it; `LanguageInput` handles selection and focus consistently.
- Translation suggestions do not show source links or the lookup notice; typing automatically queries Wikimedia. See [translation suggestions](../../specs/translation-suggestions.md) for supported languages and limitations.
- `Ui/Training/CasinoTable.cs`: the scene on a 1440×900 canvas inside a `Viewbox`; `CasinoTable.Stage.cs`: its movements. What differs between tables is in `TableScene.cs`, the two ways of deleting (scissors, basket) in `Eraser.cs`.
- `Training/Projection.cs`: the camera of a person seated at the table. Cards and scissors live in table coordinates and are mapped to the screen by a perspective matrix; the pointer is mapped back. The card being read is raised towards the viewer (`CardControl.ReadingTilt`); the cloth runs past every edge, without rails (the owner disliked them). The translation side is the same ivory a shade deeper (the owner rejected a different hue). A flip turns the card about its diagonal and swaps sides at `CardControl.EdgeAngle`, where it is edge-on to the viewer (not at 90°).
- `Training/CardControl.cs`: a card placed by a `Pose` (position, turn, flip, tilt, height), with its shadow on the cloth and a moving sheen. `ScissorsControl.cs`: two halves turning about the screw.
- Dragging the card: onto the pile is "remembered" (as is a tap on the right half; the left half flips), onto the scissors deletes, onto the deck is Back (only with a pile; the card turns face down over the deck).
- The scissors lie at the top middle, below the card layer (the owner saw them float over the card); `ZIndex` lifts them only while cutting.
- The cloth is velvet: grain and brushed nap sit in the base colour, because the denoiser smooths bump-only detail.
- The evening, chess and typewriter tables share one wood, `walnut_boards` in `casino.py`; each keeps its own light. On the typewriter table the deck and the pile lie lower than elsewhere (`PileCentre`), clear of the basket, and the tray in `table_typewriter` must stay under the pile.
- Chip and scissors shadows are separate pictures (`*-shadow.png`, made from their outlines): the object moves or lifts, the shadow stays on the cloth. The owner rejected baked and barely visible shadows.
- Restarting a finished deck gathers the pile, riffle shuffles and bridges it; `BentCard.cs` bends a card from strips for the bridge.
- `Training/Animator.cs`: own tweening on the compositor frame callback, so frames can be measured and tests can switch motion off (`Instant`).
- The deck on the table opens the choice of decks, as on the WinForms table. The chooser fills each row with up to four tiles, reducing the column count as the window narrows.
- Writing on the table lies on plates (`Look.Plate`): on bare cloth or wood it was hard to read.
- The button row does not move while a card is in the air, and "Back" keeps its place, disabled, when there is nothing to take back.
- A change of theme or language builds the screens anew, so nothing visual may be a field that outlives `ShellView.Build`. A change of card face or back rebuilds the table and other hidden pages with cards; the open appearance page stays in place.
- The typewriter table ([spec](../../specs/desktop-typewriter-theme.md)): the machine, tray and basket are in the table picture; the card is the sheet, placed above the platen; the typewriter `TableScene` switches the card font, the basket (a picture of its own, `wastebasket`, rocked under the pointer, lit only while a card is dragged) in place of the scissors, and typing letter by letter (nothing waits for it). Its picture and `casino.py` share the places of the basket, tray and platen.
- Card backs that bring their own face (`CardBack.Paper`, `CardBack.Sheets`) are told apart in `CardControl` by the picture name, whatever face is chosen. To the user they are not backs but kinds of card: `Views/CardStyleChoice.cs` offers the kind (playing cards, paper slips, typed sheets) and, for playing cards only, the back; the Appearance page and the deck settings share it. `Views/CardPreview.cs` shows the back, word and translation with `CardControl.LieFlat` ([spec](../../specs/desktop-card-appearance.md)). Toned copies of the sheets: `casino.py -- sheets-toned`.
- Decks page (`Ui/Views/DecksView.cs`, [spec](../../specs/desktop-decks.md)): a full-height deck list sits at the right, with compact details and persistent deck-language selectors immediately to its left. `TableBackdrop` matches the training table's framing, and the deck, chips and `DeckCardMotion` reuse the training assets and card flights. A snapshot of the editor is the face of the training card during its flight and flip; its back follows the selected deck. The same applies when adding a card, and input stays locked during motion. Navigation chips use the training table positions and scale; the browsing hint appears when hovering over the arrows, and the forward chip offers editing when the new-card draft is shown. The contextual new-card chip has a rendered plus for each table theme. The card content scrolls within a fixed area; `CardSuggestionsView` owns delayed lookup and styles suggestions with the face's ink. Browse with the chips, a drag or Alt+Left/Right; an explicit new-card action leaves browsing. The new-card draft is retained, editing uses full word data and versioned updates, and unsaved changes offer save/discard/cancel. Translations have no three-line UI limit; explanation and mnemonic retain their limits.
- My words ([spec](../../specs/desktop-words-catalog.md)): paper slips retain the sortable columns; details use the chosen face, except that a word in a Paper or Sheets deck wears that deck's own face and ink. The Sheets detail card samples the plain paper below its printed rule so that stretching cannot put the rule through text. The detail card has at least the standard card proportions and grows for longer contents. Below 1050 logical pixels a button switches between the list and details without clearing the selection.
- A back belongs to a card (`Art.BackOfDeck`), so mixed decks show mixed backs; the stack shows the next card's (`IWordTrainerService.PeekNextWord`).
- Cut paper (`CardBack.Paper`) is drawn, not rendered: `PaperScrap` builds the outline from the word id over `paper-sheet.png`, so each card has its own size; it covers both sides, and the face chosen for the app does not apply.
- The face of playing cards is chosen per deck in its editor or Appearance; applying it to all also sets the default for new decks. `UiSettings` stores faces on this device separately for local and server modes, using the old global face as fallback. Paper and sheet decks keep their own appearance. The server stores the back; `DeckBacks` also keeps it in `UiSettings`, so that choices made earlier are not lost.
- The deck editor uses `CardCarousel` for both faces and backs: the wheel and arrow buttons animate only the horizontal viewport; dragging also moves it without selecting a card, while a click changes the draft. The global face action is on Appearance.
- Two dark tables. Night is for the least light: its `Look` is grey and `Art.Night` swaps in graphite faces and matching ink on training, Decks and word details, regardless of the stored face; face-selection thumbnails retain the original artwork. Evening is the everyday dark one: a lamp from the far right, the chosen face and every colour, only muted (`-evening` pictures). Both sets are copies made by the `night` and `evening` assets of `casino.py`: render both again after changing a face, back, leather button, scissors or the rail.
- Reminders ([spec](../../specs/reminders.md)): `--remind` is run by a daily task of Windows Task Scheduler, shows no window and ends; `--open` comes from a click on the notification. `VT_LIVE_TASK=1` also tests the real scheduler.
- Unexpected failures go to `%LOCALAPPDATA%\VocabularyTrainer.Desktop\logs` (`Presentation/ErrorLog.cs`); the window reports them and stays open.
- Every control keeps a hover hint (`Widgets.Tip`) true to what it does. A text that does not fit shows itself whole on hover (`Views/TrimmedText.cs`), so a long translation needs no shortening. German and the other languages address the user formally, except Spanish (tú); a deck is Stapel / mazo / колода also in server messages. The table tells a screen reader the word and the answer through an unseen live-region text.
- The app icon is `Ui/Assets/icon.ico`, drawn by the `icon` asset of `casino.py` (a plainer drawing up to 32 px).
- A button carrying a picture rises without a transition and by whole screen pixels (`Widgets.KeepPicturesSharp`), or fine lines crawl.
- Motion is off when Windows animation effects are off.
- Pronunciation: on Windows the training card and saved-word details use the same speaker controls, shown only after audio is ready; press to play or pause, press again to resume, and replay from the beginning with the arrow while paused. The client polls while generation is pending and stops when the word or page changes; sample-data mode does not offer it. Windows playback uses a temporary WAV removed on stop; a crash can leave that file behind. Setup and limitations are in [pronunciation.md](pronunciation.md). Interface sounds are not implemented.

## Textures

Rendered with Cycles by `design/blender/casino.py` into `src/clients/app/VocabularyTrainer.Ui/Assets/`:

```powershell
& "C:\Program Files\Blender Foundation\Blender 5.3\blender.exe" -b --factory-startup --python design/blender/casino.py -- table chips keys tags   # typewriter: table-typewriter typekeys typed-sheet index-cards paper-ball wastebasket
```

- Without names after `--` everything is rendered (it takes the GPU). While the owner is using the GPU set `VT_CPU=1`: the processor renders it, the three tables taking the longest.
- The tables, decks and buttons are rendered through the seated camera and placed by the same numbers as `Projection.cs`: change both together. Card faces, back and scissors are flat and get their perspective in the app.
- Each theme has its table and its buttons (chips, computer keys for evening and night, paper tags, board squares); tables are rendered larger than the design surface (`CLOTH`), and `CasinoTable` enlarges the picture for a window it still does not cover, so no window shape shows an edge.
- The card backs are our own designs in the manner of a classic poker deck; do not copy a real brand's artwork. `VT_BACKS=wheels,gold` renders only those of `card-back`, `deck`, `night` and `evening`; a new back also goes to `BACKS` in casino.py, the end of `CardBack` (stored as a number), `Art.BackPicture` and the deck settings.
- Frame measurements mean nothing while something else loads the GPU: check `nvidia-smi` first.

## Traps

- `TableView` is a control of Avalonia itself.
- A local named `from` followed by `with` parses as a query expression.
- A headless window does not tick animation frames while nothing changes: tests set `Animator.FrameSource` and feed them.
- Stacked cards must not all cast shadows (`CardControl.CastsShadow`), or the stack sits in a black blot.
- Headless tests share one `HeadlessUnitTestSession`: a second one in the process hangs the run.

## Setup and updates

```powershell
powershell -File tools/desktop-installer/build.ps1 -ApiUrl https://the-public-address
```

`artifacts/desktop-installer` gets `VocabularyClub-win-Setup.exe` and the update files; keep the earlier files there so that a delta is built. `-Version` overrides the project version. The setup is unsigned, so Windows warns. The pack id is `VocabularyClub`: the program lives in `%LOCALAPPDATA%\VocabularyClub`, which uninstalling deletes, so user data must never go there.

An installed copy checks `UpdateSource` of `appsettings.json` at start ([AppUpdates.cs](../../src/clients/windows/VocabularyTrainer.Desktop/AppUpdates.cs)); a build run from source never does. A release is published to GitHub with `dotnet vpk upload github --repoUrl <repo> --outputDir artifacts/desktop-installer --token <token> --publish` (not tried yet). The `Velopack` package and the `vpk` tool in `dotnet-tools.json` must stay at one version.
