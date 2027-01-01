# New Windows client on Avalonia

**Status:** implemented except sounds, installer and updates; the owner reported the checks complete (2026-12-29), separate items were not re-checked

**Updated:** 2026-12-27

## Problem and goal

WinForms 0.9.0 works but looks like good coursework: GDI+ draws on the CPU and has no animation system. A second client with top-class design, textures and motion is needed. WinForms stays in the repository unchanged.

## Scope and decisions

- In scope: a new application `src/clients/windows/VocabularyTrainer.Desktop` in this repository with the same capabilities as WinForms 0.9.0: sign-in, registration and password reset; training with both algorithms with "Back" and early practice; decks and adding words; "My words"; account; appearance; ru, en-US, de.
- Out of scope: mobile builds, import and export, offline mode, new learning features, WinForms changes.
- API changes are only additive, in `/api/v1`, and only if the design needs them.
- The order is strict: design → training prototype → the rest. Each of the first two stages ends with the owner's decision.

## Technologies

| What | Choice | Why and what to check |
| --- | --- | --- |
| UI | Avalonia 12 (latest stable 12.2.2), .NET 10 | GPU, same language, a way to iOS and Android |
| Pattern | MVVM, CommunityToolkit.Mvvm | Bindings instead of hand-written presenter/view |
| Shared code | `Client.Core`, `ApiClient`, `Api.Contract`, `Common` unchanged | Already `net10.0` without a Windows dependency |
| Effects | Avalonia compositor animations; light, glare and paper by SkiaSharp shaders | The prototype proves smoothness and shader support |
| Volume | Cards, deck and table pre-rendered in Blender; 2.5D transforms in the application | Avalonia has no full 3D |
| Platform parts | Token (DPAPI) and settings storage behind interfaces; its own session file | Do not touch WinForms and do not hinder porting |
| Tests | `VocabularyTrainer.Desktop.Tests`, Avalonia.Headless | Models and screenshots in CI without a window |

Open questions: product name and icon; sound.

## Design: what to decide before code

1. Metaphor and direction: decided, see below.
2. Which sketch is accepted and what to fix in it.
3. References: 3–5 applications, games or screenshots and what exactly is liked in them.
4. Themes and backs: the content of the sets besides three themes.
5. Motion: restrained or playful; sound.
6. Gestures: mouse, keyboard (as in `docs/assistant/winforms.md`), swipe.

Decided by the owner:

- The "material table" direction. The main theme is a casino club in the spirit of the current Emerald: textured green cloth, game styling.
- Two more themes: evening in a dark room with a lamp and day at a table in sunlight.
- The discard pile is invisible while empty; it holds carelessly scattered cards, not a second neat deck.
- Realistic scissors lying on the table with the caption "Delete word" always on screen (not the WinForms icon); targets are visible while dragging.
- Every table has its own buttons: chips only on the game one, leather in a brass frame in the evening, paper signs in the day.
- The evening scene has no lamp in frame: only dim light on the table.
- Everything is comfortable on a touch screen (large targets).
- The application theme and the card back are chosen separately; other view settings come later.

Sketches: `design/sketches/` (club, dragging, evening, day), build `bash design/sketches/render.sh`. **These are only mock-ups.** The final application must look much better: real textures, light and animation (Blender, shaders). The mock-ups set composition and mood and are no sample of quality.

Stage result: 2–3 sketches of the training screen to choose from, then `docs/assistant/design-system.md` (colours, fonts, spacing, materials, animation durations and curves).

## Tools

| Tool | Needed | What for | Who installs |
| --- | --- | --- | --- |
| Blender (current LTS) | yes | Models and textures; I drive it by scripts without the interface | owner |
| References | yes | The quality bar | owner |
| Photoshop 2020 | optional | Already installed; manual finishing | — |
| Illustrator, Figma | no | I write vectors in SVG, sketches in code | — |
| Fonts and textures under free licences (OFL, CC0) | as chosen | Downloads are agreed separately, licences recorded in the repository | together |
| Artist | optional | Branded illustrations and icon: without them it will be clean but not necessarily distinctive | owner |

## Scenarios and acceptance criteria

- [ ] AC1. Sketches accepted on 2026-12-25, the design system not written yet. The owner chose one of the sketches; the design system is written.
- [x] AC2. Training prototype: dealing, turning, swipe to discard, deletion, "Back" on demo data.
- [ ] AC3. On the owner's machine the prototype animations keep the screen refresh rate without noticeable stutter (frame measurement and the owner's judgement).
- [ ] AC4. The owner compared the prototype with WinForms and confirmed continuing.
- [ ] AC5. All "In scope" capabilities work with the current API.
- [ ] AC6. The interface is not cut at 100–200 %, in three languages, at the minimum window size.
- [ ] AC7. Everything is reachable from the keyboard; with Windows animation effects off, motion is removed.
- [ ] AC8. WinForms builds and passes its tests without changes.

## Implementation plan

| Stage | What we do | Done when |
| --- | --- | --- |
| 1. Design | Conversation, references, sketches, design system | AC1 |
| 2. Prototype | Project, table and card, animations, first Blender renders, frame measurement | AC2–AC4 |
| 3. Frame | Navigation, themes, localization, sign-in and session, tests and CI | sign-in to a real account |
| 4. Training | Connect `WordTrainerService`, grades, "Back", counters, hotkeys | parity with WinForms |
| 5. Decks and words | Decks, adding and editing words, search and filters | parity with WinForms |
| 6. Account and appearance | Profile, sign-in methods, sessions, themes | AC5 |
| 7. Polish | Micro-animations, scaling, accessibility, performance | AC6–AC8 |

Installer and updates follow the [launch plan](public-launch.md) (AC8–AC10 there), after stage 7. Server stages of the launch do not depend on this client. Timing is estimated after the prototype.

- Data and migrations: not affected.
- Security: the token only in DPAPI, no secrets in the repository.
- Heavy sources (`.blend`): whether to keep them in the repository or through Git LFS is decided at stage 2.

Stages 3–7 without a server are laid out in [desktop-parity.md](desktop-parity.md); connecting the API comes after them.

## Verification of the result

| Criterion | Check | Result |
| --- | --- | --- |
| AC1 | Owner's decisions | Mock-ups accepted; design system not written |
| AC2 | Desktop tests (11), scene snapshots | Passed 2026-12-25 |
| AC3 | `--demo`, Release | Not confirmed: before the new textures the median was 9–14 ms; after them, with a free graphics card and the window off screen, median 16.7 ms, 95 % 25–31 ms, worst frame 50–58 ms |
| AC4 | Owner's decision | Not done |
| AC5–AC7 | Desktop tests, manual run with the API | Not done |
| AC8 | CI | Not done |
