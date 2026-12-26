# Avalonia client

`VocabularyTrainer.Desktop`, the second Windows client; scope and stages are in [the specification](../../specs/desktop-client.md). So far it is a prototype of the casino table: demo words, no server, no other screens.

## Run, test, measure

```powershell
dotnet run --project VocabularyTrainer.Desktop -c Release
```

```powershell
dotnet test --project tests/VocabularyTrainer.Desktop.Tests
```

- `VocabularyTrainer.Desktop.exe --demo <file>` plays flip, discard, Back and delete, writes frame intervals to the file and closes.
- With `VT_SNAPSHOTS=<folder>` the tests save a picture of each scene there: look at it after visual changes.

## How it is built

- `Training/TrainingSession.cs`: where each card is, no drawing. It will give way to `WordTrainerService` from `Client.Core`.
- `Training/CasinoTable.cs`: the scene on a 1440×900 canvas inside a `Viewbox`, built in code; movements, drag, keys, delete confirmation.
- `Training/Projection.cs`: the camera of a person seated at the table. Cards and scissors live in table coordinates and are mapped to the screen by a perspective matrix; the pointer is mapped back. The card being read is raised towards the viewer (`CardControl.ReadingTilt`); the cloth runs past every edge, without rails (the owner disliked them). The translation side is the same ivory a shade deeper (the owner rejected a different hue). A flip turns the card about its diagonal and swaps sides at `CardControl.EdgeAngle`, where it is edge-on to the viewer (not at 90°).
- `Training/CardControl.cs`: a card placed by a `Pose` (position, turn, flip, tilt, height), with its shadow on the cloth and a moving sheen. `ScissorsControl.cs`: two halves turning about the screw.
- Dragging the card: onto the pile is "remembered", onto the scissors deletes, onto the deck is Back (only with a pile; the card turns face down over the deck).
- The scissors lie at the top middle, below the card layer (the owner saw them float over the card); `ZIndex` lifts them only while cutting.
- The cloth is velvet: grain and brushed nap sit in the base colour, because the denoiser smooths bump-only detail.
- Chip and scissors shadows are separate pictures (`*-shadow.png`, made from their outlines): the object moves or lifts, the shadow stays on the cloth. The owner rejected baked and barely visible shadows.
- With every word deleted the table says so and offers no restart.
- Restarting a finished deck gathers the pile, riffle shuffles and bridges it; `BentCard.cs` bends a card from strips for the bridge.
- `Training/Animator.cs`: own tweening on the compositor frame callback, so frames can be measured and tests can switch motion off (`Instant`).
- Not yet there: MVVM, resources and translations (texts are in `Strings.cs`), themes, switching motion off with Windows animation effects.

## Textures

Rendered with Cycles by `design/blender/casino.py` into `Assets/`:

```powershell
& "C:\Program Files\Blender Foundation\Blender 5.3\blender.exe" -b --factory-startup --python design/blender/casino.py -- table chips
```

- Without names after `--` everything is rendered (a few minutes on an RTX card; it takes the GPU, so not while the owner is using it).
- The table, deck and chips are rendered through the seated camera and placed by the same numbers as `Projection.cs`: change both together. Card faces, back and scissors are flat and get their perspective in the app.
- The card back is our own design in the manner of a classic poker deck; do not copy a real brand's artwork.
- Frame measurements mean nothing while something else loads the GPU: check `nvidia-smi` first.

## Traps

- `TableView` is a control of Avalonia itself.
- A local named `from` followed by `with` parses as a query expression.
- A headless window does not tick animation frames while nothing changes: tests set `Animator.FrameSource` and feed them.
- Stacked cards must not all cast shadows (`CardControl.CastsShadow`), or the stack sits in a black blot.
- Headless tests share one `HeadlessUnitTestSession`: a second one in the process hangs the run.
