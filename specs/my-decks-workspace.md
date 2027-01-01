# My decks: cards and deck management

## Goal and decision

Combine adding words and managing decks in one My decks section. The chosen deck is the destination of the new card. The word draft is kept when the deck changes. Deck settings open inside the section; existing operations and server limits are kept. Search and editing of words stay in My words. API and database do not change.

## Criteria and check plan

- Navigation and Add word links open the single section; the deck list is synchronized with the card destination.
- Creating, changing and deleting decks keeps the existing validation and confirmation. On a deck change unsaved settings are not lost without a warning.
- Adding keeps translations and additional fields; an error does not clear the input. After a successful response a short animation shows the writing and the card flying into the stack, then a new card is available. With Windows animations off the transition is instant.
- The counter updates after a successful add. With no decks, creating one is available.
- Check the WinForms Release build and, if possible, interactive scenarios; record what is unchecked below.

## Check result

- `dotnet build src/clients/windows/VocabularyTrainer.WinForms -c Release --no-restore --disable-build-servers -m:1 -o VocabularyTrainer.WinForms/bin/Release/decks-workspace` succeeded without warnings or errors. The standard output exe was taken by a running application, so a separate folder was used.
- On a created form with demo data four sections, changing deck with the draft kept, card destination, blocking and restoring input during a request, clearing the card and choosing a deck programmatically were checked. At minimum size the layout was checked and the squeezed translation field fixed.
- A full interactive run with a server, visual judgement of the animation and checks on different physical DPI were not done.

## Refining the visual decision

The user's visual reference is the approved My decks mock-up: separate large stacks in the left column, a central card with fields on its surface, a large chosen stack on the right, free background and a subtitle. The storyboard at the bottom of the mock-up illustrates the animation and is no element of the working screen. At small width the composition must stay suitable for input and scrolling. Check: snapshots of the real form with demo data at normal and minimum size, Release build.

Check of the refined design: the Release build in `bin/Release/decks-workspace` passed without errors or warnings. On a form with demo data deck choice, keeping the draft, adding and resetting an additional line, input blocking and layout at minimum size were checked. The snapshot was made from the form itself; deck graphics are drawn by WinForms and do not reproduce the photorealistic texture of the illustration pixel for pixel. A full run with a server and a visual check of the whole animation were not done.

## Detailing graphics and animation

Paper texture, rounded layered stacks, a metal clip and icons match the mock-up composition. After a successful server response a pen appears and writes word and translation in turn, the card flies into the chosen stack, then a new empty card flies into the editor. During the animation input and destination change are blocked; with system animation off the transition is instant. Check: Release and sequence frames on a demo form.

Check of the detailing: the Release build in `bin/Release/decks-workspace` passed without errors or warnings. On a demo form frames of writing, flying into the right stack area and appearance of a new card were obtained and reviewed. Blocking of the editor and deck choice during animation and restore after the timer ends were checked. Texture and clip are drawn programmatically; a real save through the API was not checked.

## ImageGen resources

Photorealistic raster resources for paper texture, stack, clip and pen are embedded in WinForms. The animation card has flashcard proportions and a limited size independent of the editor. Deck colour and name are set dynamically. Check: snapshots of the form and three animation phases, Release.

Resource check: WinForms Release and the demo form scenario passed; normal and minimum window sizes, frames of writing word and translation, flight and appearance of the new card were checked visually. Validation of a filled card and input restore after the timer were checked. Saving through the API was not run in this check.

The resources were created with the built-in ImageGen and saved in `src/clients/windows/VocabularyTrainer.WinForms/Assets/Decks`. Prompts: a dark even fibrous paper without objects; an isolated bulky stack with rounded corners and an empty face; a separate black metal clip with a silver handle; an isolated vertical black ballpoint pen with a silver tip. A transparent background was asked for all objects except the paper texture.

## Synchronizing the editor with the animation

Clips are removed. The compact editor has limited width and height, and animation frames use its actual geometry and field positions. Writing starts on the same card, then it moves into the deck and a clean card returns to the exact editor position. Interrupting by switching tab, resizing or closing ends the animation and restores the state. The add operation stays blocked until the sequence ends.

Synchronization check: the standard build `dotnet build src/clients/windows/VocabularyTrainer.WinForms -c Release --no-restore --disable-build-servers -m:1` succeeded with 0 errors and warnings. On a demo form frames of start, writing, contact with the deck, arrival and end were checked; the final frame uses the same snapshot and editor coordinates. Timer completion, interruption by resizing and tab switching, keeping the block until the operation ends and restoring input were checked programmatically. Normal and minimum windows checked. A full operation with the API was not run in this check.

## Scrolling and performance

The deck list takes the full height down to the fixed bottom button and keeps the chosen deck and scroll position on refresh. List card size is stable when a scrollbar appears. When maximized the work area is limited in width, keeping the full list height. Stack images and editor background are cached by size, paper is not rescaled on repainting child fields. The animation works with a limited area of editor and stack instead of a snapshot of the whole page. An ordinary card is cleared without recreating the translation line, and input blocking does not disable the whole parent panel.

Demo form check: 24 decks, a maximized window, scroll position 12 was kept after a counter change and animation, the chosen deck stayed. List height 1131 px at the current DPI. Over 120 frame draw calls the median was 2.34 ms, 95th percentile 4.37 ms; animation preparation 98.6 ms on first start, 50.1–61.9 ms in later scenarios, a maximized window included. Drawing into a bitmap was measured, not the actual frame rate on a monitor; real API requests were not run. Normal and minimum window, maximizing, interrupting the animation by resize or tab and input restore were checked.

## Adaptive scaling

The width limit of the whole work area is removed. Sizes of the editor, fields, fonts, buttons and the right stack grow with available width and height, DPI considered. Scale is limited to 1.65 to keep sizes comfortable, and the list uses the full height. List row height is limited to the value WinForms allows. When the window shrinks the editor returns to compact size and fields keep an accessible height.

Demo form check at 125% DPI: in a maximized window the editor is 711×536 px, after restore 326×325 px; the translation area 258×90 px. 24 decks, keeping scroll position, animation and return from full screen were checked. A full scenario with the API and separate physical monitors not checked.

## One styling of training and editor

The section is called Add Words & Decks, the language is shown by its full English name with safe display of an unknown code. The card is a little lighter, the same paper texture is used for training and editor cards, the stack texture is also used in training and deck choice. Check: Release, visual check of the training card and empty and non-empty stack, language and navigation.
Check: WinForms Release built without warnings or errors; on a demo form the full name English, the move to the training screen and both card sides, and the existing animation and navigation were checked. The stack and card face were checked visually. The editable training text field area stays plain because of the native TextBox, to keep scrolling and selection of long text. A real API and physical DPI not checked.

## Frame rate

Animation timers request updates at 8 ms intervals. In training, near a frontal position the image is drawn directly, keeping perspective projection for a noticeable turn. Progress is still determined by elapsed time. The Windows message timer and interface load limit the actual rate; 120 FPS is not guaranteed. All animation stages, interruption, scrolling and scaling were checked on a demo form. In a bitmap measurement the median frame was 3.40 ms, 95th percentile 5.82 ms, different phases included. This is drawing time, not actual on-screen FPS.

## Animation and colour of a new deck

A repeated click must not show a still side over a playing turn. On saving a card the editor fields smoothly give way to the paper surface on which the pen writes word and translation. The creation dialog offers a colour choice; the chosen colour is saved in local WinForms settings for the current user and used on both tabs. It is a device setting and is not synchronized through the API. Cancel and a deck creation error save no colour. Check creation, re-sign-in, different decks and animation, build WinForms Release.

Check: the Release build passed without errors or warnings. On a demo form a repeated mouse release during a turn with no overlap of the card side, the paper writing stage, saving the chosen colour to a local file, creation and reset of fields, and existing navigation and scrolling were reproduced. The look of the creation dialog was checked. Saving a deck through a real API, re-sign-in with a working server and interactive colour choice in ColorDialog were not run in this check.

## Deck colour in the database

The colour is stored on the server as an optional RGB number from 0 to 16777215. New clients send it on creation, the response and GET return it. A missing colour on update keeps the former value so that old clients do not erase it. For old decks NULL keeps the former local or fallback colour; local settings are not moved automatically. Migration 005 runs before deploying the API. Check builds, contract and old PUT compatibility and the OpenAPI update.

Check of the colour in the database: migration 005 applied to the configured local SQL Server, column and constraint presence checked. A transactional check of writing and reading the colour and updating without colour was run with rollback. Deserialization of old requests, creating a coloured deck, keeping the colour on update without the field, rejecting out-of-range values and JSON round trip were checked. WinForms applies the colour from the server DTO on a demo form. API and WinForms Release build. OpenAPI exported, SDK created from the snapshot. Existing local colours are not written to the database automatically and remain a fallback for NULL. The IIS API was not redeployed.

## Editing the colour

The colour is chosen in deck settings and saved through the existing PUT. The local file is no longer read or written. Decks with NULL are shown in one colour #385391 until the user sets one. A colour change counts for close confirmation; a request error leaves the form open. An old client with a PUT without colour does not change the database colour. Check creation, change, cancel, display in both sections and Release.

Check of colour editing: on a demo form the settings window opened with the server colour, the change passed RGB through the view model, the updated DTO applied to the deck, NULL got #385391. An HTTP client check confirmed the colorRgb field in PUT. Release build succeeded; a real colour dialog and saving through a deployed API not checked. Local colour files are no longer used, existing files were not deleted.
