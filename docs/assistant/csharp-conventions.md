# C# conventions

## Naming Conventions

### Domain: entities vs models

The `Domain` project has two parallel naming spaces:

- `Domain/Entities/` — used by `DataAccess` and `Application` (map 1:1 to DB tables, EF Core-aware via Fluent configurations).
- `Domain/Models/` — DTOs passed at service boundaries and surfaced to the API.

Keep new features in the correct folder.

### Api.Contract DTOs

Strictly for HTTP wire serialization. **Never** reference them inside `Application`, or `DataAccess`.

### Controller using-aliases

Controllers alias both `Api.Contract` and `Domain.Models` types at the top of the file when names clash:

```csharp
using AddWordRequest = VocabularyTrainer.Api.Contract.Words.AddWordRequest;
using DomainAddWordRequest = VocabularyTrainer.Domain.Models.AddWordRequest;
```

### Code formatting

- **Comments** — add `//` or XML doc **only** when something is **non-obvious** from the code alone (invariants, wire quirks, concurrency, why an API ignores a parameter). Do **not** restate what the type/method name already says, do not duplicate `AGENTS.md`, and avoid decorative section banners (`// ----- …`). Prefer naming + structure over narration.

- **Do not column-align declarations.** No padding return types, identifiers, parameter lists, or assignments with extra spaces to make them line up vertically. One space between tokens — that's it. Aligned blocks look pretty for one commit and become noise on the next: every rename or signature change forces a whitespace-only re-align that pollutes diffs and reviews, and sustaining it long-term is impossible. Let the formatter do its job.

  ```csharp
  // BAD — vertically aligned signatures
  Task<Result<List<WordDto>>>              GetCandidatesAsync     (int userId, DictionaryScope scope, int limit);
  Task<Result>                             ApplyReviewAsync       (ReviewWordRequest request);
  Task<Result<IReadOnlyList<ReviewGrade>>> GetSupportedGradesAsync(int dictionaryId, int userId);

  // GOOD — single space between tokens
  Task<Result<List<WordDto>>> GetCandidatesAsync(int userId, DictionaryScope scope, int limit);
  Task<Result> ApplyReviewAsync(ReviewWordRequest request);
  Task<Result<IReadOnlyList<ReviewGrade>>> GetSupportedGradesAsync(int dictionaryId, int userId);
  ```

  The same rule applies to fields, properties, local variables, and `using` aliases.

### C# control flow, naming, and spacing (solution-wide)

- **Indentation** — use **tabs** only (no space-based indentation for code). Repo [.editorconfig](../../.editorconfig) enforces this for `*.cs`.

- **Vertical density** — do not run more than **2–3 non-empty lines** in a row without a **blank line** between logical steps (group variable setup, then a blank line, then control flow, etc.).

- **Ternary operator** — **always three lines**: condition, then `?` arm, then `:` arm (each typically on its own continuation line). When a **method or property `return`s** a ternary, use a **`get`/`return` block** (or a statement body), not a one-liner expression-bodied member, and keep the ternary on those three lines inside braces.

- **`if` / `else if` / `else`** — omit braces **only** when the branch is a **single short line** (e.g. `if (x) return;`). If **any** branch uses a block `{ ... }`, then **all** branches in that `if` / `else` chain must use braces, even when another branch is only one statement.

- **`foreach` / `for` / `while` / `do`** — the body is **always** a braced block `{ ... }`, never a single statement hanging under the loop header.

- **LINQ / complex expressions in `foreach`** — do not put a long chained call directly in `foreach (...)`; assign to a **named local** first (`languageCodes`, `orderedItems`, …), then `foreach` over that. Names must be **meaningful** (`dictionaries`, not `dicts`; `dictionary`, not `dict`).

- **Lambdas** — expression-bodied members and `=>` delegates are fine **only when they fit comfortably on one line**. If the lambda would span multiple lines, use a **named method**, **local function**, or an **explicit loop** instead.

- **Collection literals** — prefer **`[]` / `[ … ]`** (collection expressions) over **`new List<T> { … }`** or **`new List<T>()`** when the target type is satisfied by a span-backed or list-backed construct (e.g. `IReadOnlyList<T>`, `List<T>`, empty `[]`). Reserve `new List<T>(capacity: …)` only when you truly need list semantics (e.g. incremental `Add` in a loop).

### Multi-line calls and logical blocks in C# (solution-wide)

Apply this layout in **any** class or file — presenters, services, repositories, controllers, etc. Reference example: `MainFormPresenter.MyDictionaries`.

- **Blank lines inside non-trivial methods** — separate logical steps: e.g. after an `await` that assigns a result and before the next `if`; after a guard block that `return`s; before the next major statement. Use the same habit inside lambdas and local functions when they grow beyond a few lines.

- **Avoid starting a multi-line argument list on the same line as the opening `(`** when the call does not fit one line. Prefer either a **single-line** call or a **stacked** call:

  ```csharp
  var input = _addDictionaryFormPresenter.ShowModal(
    _view.DialogOwner,
    _view.NeutralCultures,
    algorithms
  );
  ```

  Rules for that shape: each **argument** on its own line, indented **one level past** the line that starts the statement (`var input = …`); the **closing `)` + `;`** alone on the last line, **aligned with the start of that statement** (same column as `var`).

- **Multi-line expressions as arguments** (e.g. a ternary passed into a method) — same idea: break after `(` if needed; place `?` / `:` arms on continuation lines; put the **closing `);`** on its own line **aligned with the start of the call** (the callee).

  ```csharp
  _view.ShowError(result.ErrorKind == ResultErrorKind.Conflict
    ? Constants.DuplicateDictionaryName
    : result.ErrorMessage
  );
  ```

- **Long `new` in a call** — prefer a **named local** (`request`, `options`, etc.) on its own line, then pass it into the method or constructor, instead of inlining a large `new` inside the call.

- **Short guards** — only when the whole `if` fits **one line** (e.g. `if (input is null) return;`). If the controlled statement is on the **next** line, use **braces**.

## Error Handling Pattern

**Rule: throw for unexpected errors, return a `Result` for expected failures.**

### What counts as expected vs unexpected

| Situation                            | Pattern                                                                    |
| ------------------------------------ | -------------------------------------------------------------------------- |
| Duplicate name constraint violation  | `Result.Failure(..., ResultErrorKind.Conflict)`                            |
| Entity not found                     | `Result.Failure(..., ResultErrorKind.NotFound)`                            |
| Validation failures                  | `Result.Failure(..., ResultErrorKind.Validation)`                          |
| DB connection refused / SQL timeout  | Throw `DatabaseException`                                                  |
| Unexpected HTTP error from the API   | Throw via `EnsureSuccessStatusCode()`                                      |
| Any other unexpected exception       | Let it propagate (caught by global handler / presenter)                    |

### Result type

There is **one** result type used end-to-end: `Common.Wrappers.Result` / `Result<T>`. It carries:

- `Successful` (bool)
- `ErrorMessage` (string)
- `ErrorKind` (`ResultErrorKind`: `Validation` / `NotFound` / `Conflict` / `Unauthorized` / `TooManyRequests` / `Unknown`)

Application services return Result or Result<T> to controllers. SQL repositories return DTOs, counts or null and translate persistence exceptions into domain exceptions. Translate expected conflicts and missing entities to Result failures in Application. Call ResolveFailure in controllers. Use ApiMappings for wire types and never accept a user id in a request.

Set ErrorCode for specific business failures such as word.already_exists. BaseApiController maps ErrorKind to an HTTP status and ProblemDetails.code. ApiClient translates expected statuses into Result failures and preserves the code. Clients should branch on codes or ErrorKind and avoid parsing detail text. Unexpected exceptions reach GlobalExceptionHandlerMiddleware or the client presenter.

### WinForms presenter

All async presenter actions are wrapped in `ExecuteIfFreeAsync`, which sets an `_isBusy` guard and catches:

- HTTP failures → a user-facing connection or request error
- `Exception` (catch-all) → `_view.ShowError(string.Format(Constants.UnexpectedError, ex.Message))`

Expected failures (duplicate name, user not found) come back as `Result` from services and are checked inline. Branch on `result.ErrorKind` to pick the right user-facing message:

```csharp
var result = await _dictionariesClient.AddAsync(request);
if (!result.Successful)
{
    _view.ShowError(result.ErrorKind == ResultErrorKind.Conflict
        ? Constants.DuplicateDictionaryName
        : result.ErrorMessage);
    return;
}
```

Sign-in goes through `IAccountClient` (`LoginFormPresenter`), which returns the same `Result` with `ErrorKind`. An expired session surfaces as `SessionExpiredException`, which `ExecuteIfFreeAsync` turns into a message plus an app restart.
