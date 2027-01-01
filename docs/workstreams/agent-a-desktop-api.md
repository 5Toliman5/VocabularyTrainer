# Prompt for session A: Avalonia and the real API

Copy the whole text below into a new Codex session with a separate worktree from the current develop. The prompt is self-contained, even if this file is not yet in the base branch.

```text
You are agent A in VocabularyTrainer. In parallel agent B builds the pronunciation backend. Your task is to implement the real connection of Avalonia to the existing API and bring the session and the saving of cards and progress to a checked state. Do the work, do not stop at a plan.

Isolation: work in a separate git worktree from the current develop, branch feature/desktop-api-session. If the session is already in a suitable worktree, use it. Two branches in one folder will not do. Do not switch the branch of the main working copy and do not change someone else's worktree. Do not overwrite others' changes. If the branch or path is taken, choose a free name; do not delete them.

Read AGENTS.md, docs/product.md, docs/status.md, docs/assistant/csharp-conventions.md, docs/assistant/authentication.md, docs/assistant/desktop.md and items 1–2 of specs/flashcards-stage-one.md. If docs/workstreams/parallel-flashcards.md is available, read it. There is no need to reread the whole research report. Before implementing, write a focused specs/desktop-api-session.md with scope, criteria and checks and add it to the index.

Context: Program.CreateWindow now always creates FakeBackend, AppServices registers fake clients. AppRoot takes IAccountClient from the root provider, which works with a fake singleton, but AddApiClient registers AccountClient as scoped. A real connection needs a correct session lifetime, not just a replaced registration. Server CRUD, WeightBased/SM-2, history and undo already exist.

Do:
1. An ordinary start on the real API with explicit address configuration; keep a separate demo/test mode. When the server is unavailable do not substitute demo data.
2. Protected storage of the refresh token on Windows through ITokenStore; use the existing locking and rotation rules of ApiClient and the WinForms approach, without Desktop depending on WinForms. Do not store a password or token in resources or ordinary settings.json.
3. Correct scopes for restore, sign-in, working session and sign-out. A new screen after sign-in does not lose the current authorization; different accounts do not share a token. Remove the demo code hint from a real sign-in.
4. End-to-end path: sign in → create a deck and a word → find and edit → answer and undo → close and restore. Confirmed data and answers are kept; continuing exactly the same unfinished batch is not required.
5. Check both existing algorithms, no connection, a rejected and a temporarily unavailable session, retry errors, stale update and account change. Fix only the defects needed for this real connection. WeightBased stays default; do not change current gestures and schedule.

Your files: Desktop composition/Program/AppServices/AppRoot, authorization/configuration/settings/needed resources and csproj, tests/VocabularyTrainer.Desktop.Tests, the auth part of UnitTests, docs/assistant/desktop.md and authentication.md if needed. Existing ApiClient/Auth, AuthHeaderHandler and DependencyInjection may be changed pointwise with regression tests. Do not change public client interfaces, the wire contract or the server.

Do not touch: backend/API/SQL, new pronunciation files, Client.Core training models/WordTrainerService, gestures/algorithms, FSRS, learning targets, table redesign and sound resources. If you must cross a boundary, first record the concrete blocker; do not fix neighbouring problems along the way. The UI must keep the current semantics.

Documents: during parallel work you own the shared docs/status.md, docs/decisions.md and specs/README.md. Update only your own result; do not declare pronunciation ready. B writes its own documents and finally updates the shared ones after your merge. Keep the status limit of 3000 characters and all others' facts.

Checks: dotnet build src/clients/windows/VocabularyTrainer.Desktop -c Release; dotnet test --project tests/VocabularyTrainer.Desktop.Tests; dotnet test --project tests/VocabularyTrainer.UnitTests for the affected client and authorization. Do not use a solution build. Use your worktree and local artifacts. Meaningful targeted checks first, then the needed general ones. Do not change the global build server, system time, IIS, migrations, SMTP or shared test data. SQL integration tests, if needed, only through Testcontainers.

Do a manual pass through the existing dev API on synthetic data you create explicitly. If there is no service or credentials, do not extract or print secrets: finish the independent implementation and tests and state exactly which real check remains. Do not pass off a mocked transport as a checked network or persistence. External paid actions and deploy are not assigned.

At the end: what was done, which criteria are confirmed, real commands, results and limits, list of affected shared files, contract and settings needed to run. This work merges first. Do not add pronunciation registration "for the future": a separate integration task will connect it after B.

After the checks make a commit, push your branch and open a separate PR into develop with the result of this task. This is part of the assignment. State real checks and limits in the description. Do not merge yourself and do not force-push others' branches.
```
