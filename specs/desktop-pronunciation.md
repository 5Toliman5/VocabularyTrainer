# Desktop pronunciation

Status: implemented; the owner reported the live checks complete on 2026-12-29 (not rechecked item by item).

The saved word is queued transactionally for background generation. On the training card and saved-word details, show the same accessible speaker only once the server returns playable audio; pending generation is checked again while that word remains open. Pressing the speaker starts playback, pressing it during playback pauses, and pressing again resumes. While paused, show a circular replay button that starts from the beginning. Hide controls when audio is unavailable or the language is unsupported; never block text training. Stop playback and cancel or disregard pending work when the selected word, page or session changes. Never change system volume or training state. Sample-data mode remains usable without a server.

The server implementation is integrated with the current `src/` layout. Its SQL migration is renumbered to 008 because 007 is already deployed. The SSDT model, migration and integration test fixture are aligned.

Verify migration on a fresh and migrated SQL Server schema, including repeat execution; test playback state, cancellation and pending/error paths with a fake player and HTTP stub, then check real playback and card changes against the actual API in a visible desktop session. Record any checks that cannot be run.

Migration verification: `dotnet test --project tests/VocabularyTrainer.IntegrationTests -- --filter-class '*MigrationTests*'` passed both tests using SQL Server in Testcontainers. The owner applied it to the local database. Real playback with a visible Desktop and deployed API is not yet verified.

Desktop verification: the full suite passed 102 tests with two live-API tests skipped. Focused tests cover saved-word selection, unavailable and late audio, pause, resume, replay and playback completion. Native Windows playback was tested with a silent WAV. Headless tests check the training and saved-word icons and screenshots. Real playback in a visible window remains unverified.
