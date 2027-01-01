# Rules owned by the server

**Status:** implemented

**Updated:** 2026-12-27

## Problem and goal

Some rules are decided by the client in C#, so a client in another language would have to repeat them or would behave differently. Goal: the client only shows what the server declared.

## Scope and decisions

Only additive changes to `/api/v1`.

| Now | Will be |
| --- | --- |
| `WordTrainerService` knows that a forgotten SM-2 card is repeated in the same batch | a card has the field `repeatGrades`: after which grades to show it again |
| clients derive the presence of a schedule from the algorithm code | `hasSchedule` on the algorithm and on the deck |
| the client trims spaces around names, words and translations | the server trims |
| dates in responses have no UTC mark | all response dates are marked UTC |
| a deck's back is stored only on the computer | `cardBack` of the deck on the server |
| a web page from another origin cannot call the API | a list of allowed origins `Cors:AllowedOrigins`, empty by default |

- Stays on the client: the queue of loaded cards and the "Back" stack (the server itself checks that the last answer is being undone), grade names and help texts, appearance and language.
- The limit of a new card, "three translations, an explanation, a mnemonic", stays on the client: it is the height of the paper card, and editing has no limit.
- The server stores `cardBack` as a number and does not know the set of drawings; a value unknown to the client is shown as the default back. `null` when changing a deck keeps the previous value. While the server has no value, the client shows what was chosen earlier on this computer.

## Scenarios and acceptance criteria

- [x] AC1. A forgotten SM-2 card appears again in the batch; the decision is made by a response field, not by the algorithm code.
- [x] AC2. A deck and an algorithm report `hasSchedule`.
- [x] AC3. `"  cat  "` is saved as `cat`; a string of spaces is rejected.
- [x] AC4. Response dates end with `Z`; editing a word with the received `dateModified` passes.
- [x] AC5. A deck's back is saved on the server and survives a client restart.
- [x] AC6. Without CORS configuration the API behaves as before; with an origin in the list the browser gets permission.

## Implementation plan

- Domain, Application, DataAccess, Api, Api.Contract, Client.Core, ApiClient, clients.
- Data: migration `007_dictionary_card_back.sql`, applied by hand **before** deploying the new API. The old API works with the new column.
- `openapi-v1.json` is updated; old clients ignore new fields.

## Verification of the result

| Criterion | Check | Result |
| --- | --- | --- |
| AC1–AC4, AC6 | unit tests | Done 2026-12-27 |
| AC5, migration | integration tests | Done 2026-12-27: 87/87; 007 not applied to the working database |
