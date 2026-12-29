# Decisions

What was chosen and why. Add a row when a choice closes off alternatives. To reverse one, edit its row and say what changed. Do not reopen a decision without a new reason.

| Date | Decision | Why |
| --- | --- | --- |
| 2026-12-29 | At the production launch Desktop ships through the Microsoft Store; an own unsigned Velopack setup with updates from GitHub Releases is the fallback ([spec](../specs/public-launch.md)) | The Store signs and updates for free; Azure signing is not open to the owner's case and a paid certificate is not wanted now |
| 2026-12-29 | Deleting an account removes its data at once, with no soft delete or grace period | The user expects the data to be gone, and GDPR asks for it in the EU; a delayed erase with undo can be added later if the owner wants protection from mistakes |
| 2026-12-29 | Forwarded headers are accepted only from loopback and `ReverseProxy:TrustedProxies`, never from any sender (`ASPNETCORE_FORWARDEDHEADERS_ENABLED`) | A client could otherwise invent an address and escape the per-address limit |
| 2026-12-29 | All non-AI features come first, AI features are considered afterwards; internet deployment and other platforms are planned, in sequence or in parallel not yet chosen ([product direction](product.md)) | Owner's priority |
| 2026-12-28 | `Client.Local` answers like `ApiClient`, and one scenario file tests both | Screens must not differ between the modes |
| 2026-12-28 | Running local clients share a lock file; upgrade and restore need it alone, so they are refused while another client is open | A database must not change under a running older client |
| 2026-12-27 | The first version of the local mode has no pronunciation ([spec](../specs/offline-mode.md)) | Owner's choice; pronunciation is produced by the server |
| 2026-12-27 | Pronunciation uses Kokoro for regional English and Spanish, Silero for Russian and German, with shared WAV assets and a durable SQL queue ([reference](assistant/pronunciation.md)) | The owner chose the preferred samples and reuse across accounts; Silero production rights remain to be resolved |
| 2026-12-27 | A local mode on SQLite reuses the `Application` services through `Client.Local`; Avalonia keeps the server mode too, WinForms becomes local only ([spec](../specs/offline-mode.md)) | Owner wants work without a server with the same rules; one implementation serves both clients |
| 2026-12-27 | Local mode has no sign-in; one database per Windows user, shared by both clients, not tied to the SID; server words are not moved over | The Windows profile already separates users, and a backup must open on another computer |
| 2026-12-27 | SQLite schema is versioned by EF Core migrations, apart from the app and API versions; nothing is added for synchronisation yet | A newer database is refused, older ones are backed up and migrated; sync identifiers can be backfilled when Avalonia sync is designed |
| 2026-12-27 | Evening, chess and typewriter tables use one oiled walnut | Owner liked the new wood of the typewriter table and asked for it on the other two |
| 2026-12-27 | Green fans and blue lattice card backs are offered again: 14 backs, two rows of seven | Owner wants them back |
| 2026-12-27 | The language is chosen on the Appearance page and applies at once; Spanish is added to Avalonia and the server, not to WinForms | The owner asked to follow the WinForms one, which has it there; Avalonia can rebuild its screens, and WinForms is frozen |
| 2026-12-26 | The Avalonia client runs on the server by default; sample data only with `--sample-data`, never as a fallback ([spec](../specs/desktop-api-session.md)) | Invented cards shown during an outage would pass for the user's own |
| 2026-12-26 | Avalonia keeps its own refresh token, one DPAPI file per server address | A token shared with WinForms would be rotated by one client under the other; one server's token must not reach another |
| 2026-12-26 | Stage 1 is text flashcards plus on-demand pronunciation; stage 2 is audio flashcards ([stage-one plan](../specs/flashcards-stage-one.md)) | Owner accepted this order: complete usable increments within the card module before other major learning modules |
| 2026-12-26 | FSRS and a learning-target model are planned as gradual card-module iterations | Owner explicitly wants these research directions implemented progressively; exact schemas, version and migration remain to be specified |
| 2026-12-26 | Finish the flashcard module before other major learning modules; retain WeightBased as the basic/default mode and offer spaced repetition by choice ([product direction](product.md)) | Owner wants a useful simple flow even for occasional practice, with additional capabilities for different goals; research recommendations do not impose a new default |
| 2026-11 | One account with many sign-in identities; own JWT and rotating refresh tokens ([authentication](assistant/authentication.md)) | The same account must work from WinForms, a Telegram bot and future mobile and web clients |
| 2026-11 | Audience is Ukraine and the EU, possibly Russia; email codes first, phone codes later through Telegram or Viber | Vendors differ by region, so none is hard-wired. A stub SMS sender was rejected |
| 2026-12 | API owns validation, scheduling and persistence; clients only present | A new client must not need server assemblies |
| 2026-12-25; revised 2026-12-27 | 1.0 is for other people and uses a hosted server; the local mode is developed meanwhile and does not replace it | Accounts and API already exist; other clients and devices need a server. Release is far off |
| 2026-12-25 | Import and export are postponed | Owner's priority |
| 2026-12-25; direction revised 2026-12-26 | Current single-click/discard still records the highest grade with Back as the safety net; owner now plans a gradual grading-gesture redesign, exact replacement pending a focused spec | Original intent mirrored touch swipes. Owner adopted the research direction; the old behavior stays documented until the replacement is defined and implemented |
| 2026-12-25 | Undo is done on the server, only for the latest answer of a word | The answer and the previous algorithm state are stored in one transaction, so history stays consistent |
| 2026-12-25 | Arrow keys drive training (↑ flip, → remembered, ↓ forgotten, ← back) | The earlier Space, arrow and Backspace mix was too spread out on the keyboard |
| 2026-12-25 | The "Algorithm" button and the section names stay as they are | Owner's choice after a proposal to change them |
| 2026-12-25; revised 2026-12-29 | WinForms 1.0.0 is the final local-only feature state; its version is independent, its release tag will be `winforms-v1.0.0`, and outstanding acceptance checks remain open | The owner chose a separate version for the finished WinForms client; further development requires an explicit request and the public-facing client continues separately |
| 2026-12-25 | The next client is planned in Avalonia, starting with a one-screen prototype | GPU rendering and animations on the same .NET, with a path to iOS and Android |
| 2026-12-25 | API versioning: additive changes stay in `/api/v1`, breaking ones go to `/api/v2` beside it; no minor versions | Old clients ignore new fields; see [compatibility](../tools/README.md) |
| 2026-12-26 | WinForms functions are ported to the new client first without a backend, against the existing client interfaces with in-memory fakes | Owner asked for no backend yet; the server is then a change of registrations |
| 2026-12-25 | The new client keeps the card table: "material table" direction (wood, felt, paper, light) | Owner chose it over calm glass and warm illustration |
| 2026-12-25 | Main theme is a casino club (green velvet cloth; first felt, changed 2026-12-26); also an evening-lamp and a sunny-day theme; theme and card back are chosen separately | Owner likes the playful casino look; other proposals did not appeal |
| 2026-12-25 | The delete scissors and drag targets stay visible; the discard pile appears only with cards, loosely scattered; targets suit touch | Dragging must show where the card can go |
| 2026-12-25 | Each table has its own button design (chips only on the casino table); scissors are realistic objects lying on the table; no lamp is drawn in the evening scene, only its dim light | Controls and objects must belong to their scene |
| 2026-12-25 | The sketches are mockups only; the product must look far better, with real textures and animations | Sketch quality is not the acceptance bar |
| 2026-12-25 | Card movements use an own animator on the frame callback, not Avalonia transitions | Frames can be measured and tests get the final pose at once |
| 2026-12-26 | The table is seen at 32° by a seated person; Blender and the app share one camera, flat things get a perspective matrix | Owner asked for perspective; moving cards stay correct anywhere without pre-rendered frames |
| 2026-12-26 | Textures are Blender renders; the card back is an original design in the manner of a classic poker deck | Owner asked for realism and a Bicycle-like back; the brand artwork is not ours to copy |
| 2026-12-26 | The card flips about its diagonal; both sides are one ivory, the translation a shade deeper; dragging onto the deck is Back; restarting the deck gathers the pile and shuffles | Owner's requests after trying the prototype |
| 2026-12-27 | Sources are under `src/` by server, shared and client; the app is split into Presentation, Ui, SampleData and a thin Windows head | Android, iOS and Web should add a head, not copy screens ([spec](../specs/client-architecture.md)) |
| 2026-12-27 | The server owns trimming, repeat grades, the scheduled flag, the card back and UTC dates | A second client would otherwise repeat these rules ([spec](../specs/server-owned-rules.md)) |
| 2026-12-27 | Deliberate departures from SOLID are listed, not hidden | Owner asked; the list is [here](assistant/architecture-exceptions.md) |
| 2026-12-27 | Pictures stay rendered at twice the 1440×900 surface; other screen sizes get copies made from them | Already above 1440p; 3× would cost about 2.25 times the memory |
| 2026-12-27 | v1 response schemas allow unknown fields; request schemas stay closed; [oasdiff levels](../tools/oasdiff-levels.txt) lower the findings of comparing with a closed snapshot | A new response field is additive, clients ignore it; the overrides alone would leave the contract claiming otherwise |
| 2026-12-26 | The new client is navigated by a macOS-like bar at the top, always visible and the same on every table | Owner found the leather rail on the left out of place |
| 2026-12-26 | A typewriter table: the word is typed on a sheet above a machine modelled on a photograph of an office one, without its maker's name | Owner's idea; the first, toy-like model was rejected |
| 2026-12-26 | The typewriter table keeps the chosen card face and backs; its typed sheets are a separate card back that fixes the face, as cut paper does | Owner: consistency between tables |
| 2026-12-26 | The buttons of the evening and night tables are keys of a computer keyboard | Owner disliked leather pads in brass there |
| 2026-12-26 | SM-2 grades are four chips in place of "Flip" and "Remember", with captions and keys under them | Owner chose it |
| 2026-12-26 | The other screens were built without a sketch approval first | Owner chose to judge screenshots and ask for corrections |
| 2026-12-26 | Sounds will be CC0 recordings with a setting to switch them off | Owner chose recordings over silence |
| 2026-12-26 | A change of theme or language builds the views again; a card face or back rebuilds only the table | No live rebinding of every colour and text, and no flicker while comparing them |
| 2026-12-26 | The black table with everything grey, cards included, is now called Night | Owner: for use in the least light; as Evening it was too like the chess table |
| 2026-12-26 | A new deck wears white paper; a paper deck in training locks the choice of face and says why | Owner: paper on both sides is consistent, but a choice that does nothing was puzzling |
| 2026-12-26 | The icon is two fanned cards with a V | Owner asked for one; the WinForms icon is 16 px pixel art |
| 2026-12-26 | Evening is the everyday dark table: walnut, a blue mat, a dim white lamp from the right, all colours and the chosen face, muted | Owner: a comfortable dark theme, not a black one |
| 2026-12-26 | Card faces are the four WinForms themes and the medallions (the default), one for the app; a back (twelve, red by default; one is cut office paper, which also replaces the face) is set only in a deck's settings and every card wears its deck's | Owner: faces differ by colour as before, backs tell decks apart |
| 2026-12-26 | On the decks page a deck keeps the back it wears on the table and shows its colour as a paper band; the band is tinted at run time, its gold rules kept | A stack tinted whole would differ from the same deck in training |
| 2026-12-28 | To the user paper slips and typed sheets are kinds of card, not backs: the kind is picked first, back and face only for playing cards, with an example beside it; a new deck starts as playing cards (stored values unchanged) | Owner: a new paper deck made the choice of face look broken |
| 2026-12-25 | CI requires a documentation change with every code change, or a stated reason ([script](../tools/check-docs.sh)) | A written rule alone can be forgotten silently; the check cannot judge the text, only its presence |
