# Avalonia client

`VocabularyTrainer.Desktop`, the second Windows client; design in [desktop-client.md](../../specs/desktop-client.md), current scope in [desktop-parity.md](../../specs/desktop-parity.md). It has the WinForms functions on data in memory, without a server.

## Run, test, measure

```powershell
dotnet run --project VocabularyTrainer.Desktop -c Release
```

```powershell
dotnet test --project tests/VocabularyTrainer.Desktop.Tests
```

- `VocabularyTrainer.Desktop.exe --demo <file>` plays flips, answers, Back and a restart of the deck, writes frame intervals to the file and closes. It asks for an off-screen window, but the owner saw it over their work: ask before running it on their machine.
- With `VT_SNAPSHOTS=<folder>` the tests save a picture of each scene there: look at it after visual changes.

## How it is built

- `AppServices.cs` is the only place that knows there is no server: it registers `Fakes/` behind the `Client.Core` and `ApiClient` interfaces. With the server, replace `AddFakeClient`; screens and models stay (a test forbids them to mention the fakes).
- One signed-in session is one DI scope (`Views/AppRoot.cs`); signing out replaces it.
- `Presentation/`: view models without Avalonia. `TrainingViewModel` drives the real `WordTrainerService` and asks the table for movements through `ITrainingStage`. `ActionRunner` lets one action run at a time and turns a lost server or session into messages.
- `Views/`: screens built in code; `Ui.cs` holds the club's controls. `ShellView` keeps the rail on the left and one cached page per section.
- Theme, card back and language apply at once by building the views again. `Styling/Look.cs` holds each theme's colours and also dresses the standard controls.
- Texts come from `Resources/Strings*.resx` (en, ru, de) through `Strings.cs`.
- Only the interface settings survive a restart (`%LOCALAPPDATA%\VocabularyTrainer.Desktop\settings.json`); demo data returns to the start.
- Demo switches: `--signed-out`, `--slow`, `--offline`. The code "from the letter" is `123456`.
- `Training/CasinoTable.cs`: the scene on a 1440×900 canvas inside a `Viewbox`; `CasinoTable.Stage.cs`: its movements.
- `Training/Projection.cs`: the camera of a person seated at the table. Cards and scissors live in table coordinates and are mapped to the screen by a perspective matrix; the pointer is mapped back. The card being read is raised towards the viewer (`CardControl.ReadingTilt`); the cloth runs past every edge, without rails (the owner disliked them). The translation side is the same ivory a shade deeper (the owner rejected a different hue). A flip turns the card about its diagonal and swaps sides at `CardControl.EdgeAngle`, where it is edge-on to the viewer (not at 90°).
- `Training/CardControl.cs`: a card placed by a `Pose` (position, turn, flip, tilt, height), with its shadow on the cloth and a moving sheen. `ScissorsControl.cs`: two halves turning about the screw.
- Dragging the card: onto the pile is "remembered" (as is a tap on the right half; the left half flips), onto the scissors deletes, onto the deck is Back (only with a pile; the card turns face down over the deck).
- The scissors lie at the top middle, below the card layer (the owner saw them float over the card); `ZIndex` lifts them only while cutting.
- The cloth is velvet: grain and brushed nap sit in the base colour, because the denoiser smooths bump-only detail.
- Chip and scissors shadows are separate pictures (`*-shadow.png`, made from their outlines): the object moves or lifts, the shadow stays on the cloth. The owner rejected baked and barely visible shadows.
- Restarting a finished deck gathers the pile, riffle shuffles and bridges it; `BentCard.cs` bends a card from strips for the bridge.
- `Training/Animator.cs`: own tweening on the compositor frame callback, so frames can be measured and tests can switch motion off (`Instant`).
- The deck on the table opens the choice of decks, as on the WinForms table.
- Writing on the table lies on plates (`Look.Plate`): on bare cloth or wood it was hard to read.
- The button row does not move while a card is in the air, and "Back" keeps its place, disabled, when there is nothing to take back.
- A change of theme or language builds the screens anew, so nothing visual may be a field that outlives `ShellView.Build`. A change of card face or back rebuilds only the table: rebuilding the open page made it flicker.
- A back belongs to a card (`Art.BackOfDeck`), so mixed decks show mixed backs; the stack shows the next card's (`IWordTrainerService.PeekNextWord`).
- The face (`Art.CardFace`) is chosen in Appearance and brings its own ink (`Art.Writing`): the ivory one with medallions, the default, and the four card themes of the WinForms client. The back is chosen only in a deck's settings, red by default. The server has no field for it, so `UiSettings` keeps it on this machine by deck id.
- The evening table is for low light: its `Look` is grey, and `Art.Night` swaps in graphite card faces (whatever face was chosen) and the `-night` pictures, grey copies made by the `night` asset of `casino.py`. Render `night` again after changing a back, leather button, scissors or the rail.
- A button carrying a picture rises without a transition and by whole screen pixels (`Ui.KeepPicturesSharp`), or fine lines crawl.
- Motion is off when Windows animation effects are off.
- Not yet there: sounds.

## Textures

Rendered with Cycles by `design/blender/casino.py` into `Assets/`:

```powershell
& "C:\Program Files\Blender Foundation\Blender 5.3\blender.exe" -b --factory-startup --python design/blender/casino.py -- table chips leathers tags
```

- Without names after `--` everything is rendered (it takes the GPU). While the owner is using the GPU set `VT_CPU=1`: the processor renders it, the three tables taking the longest.
- The tables, decks and buttons are rendered through the seated camera and placed by the same numbers as `Projection.cs`: change both together. Card faces, back and scissors are flat and get their perspective in the app.
- Each theme has its table and its buttons (chips, leather in brass, paper tags); tables are rendered larger than the design surface (`CLOTH`), so no window shape shows an edge.
- The card backs are our own designs in the manner of a classic poker deck; do not copy a real brand's artwork.
- Frame measurements mean nothing while something else loads the GPU: check `nvidia-smi` first.

## Traps

- `TableView` is a control of Avalonia itself.
- A local named `from` followed by `with` parses as a query expression.
- A headless window does not tick animation frames while nothing changes: tests set `Animator.FrameSource` and feed them.
- Stacked cards must not all cast shadows (`CardControl.CastsShadow`), or the stack sits in a black blot.
- Headless tests share one `HeadlessUnitTestSession`: a second one in the process hangs the run.
