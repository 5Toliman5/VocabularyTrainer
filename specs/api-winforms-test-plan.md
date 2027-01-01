# Manual acceptance of API and WinForms

[Specification and criteria AC01–AC12](api-winforms-baseline.md) · [Contract](../openapi-v1.json) · [Project rules](../AGENTS.md)

## Assignment to the agent

Do an independent check of the current working tree, including new files. Run P0 first, then P1. On finding a defect save the reproduction and continue independent checks. Return a report by the template at the end. Do not change sources, do not fix the product, do not add automated tests or AI, do not publish builds. Do not treat a previous report as proof of passing.

**P0**: main path, account isolation, data safety and access revocation. **P1**: other mandatory checks of compatibility, failures and interface. Priority sets the run order. Every ID needs a fact and evidence. If part of a scenario is unavailable, split it into sub-items.

## Stand and preparation

1. Record `git rev-parse HEAD`, `git status --short`, OS, .NET SDK, SQL Server, display scale and resolution. If the received copy lacks new projects or migration 004, report an incomplete set. A single checkout of the base commit does not contain the changes.
2. Use a separate Windows profile or a disposable VM. In WinForms the token path is fixed: `%LOCALAPPDATA%\VocabularyTrainer\session.dat`. Do not open or replace the developer's file. Work with a copy of the WinForms build folder and change `ApiBaseUrl` only in its `appsettings.json`.
3. Bring up an isolated SQL Server or LocalDB with the current SSDT schema. To check the upgrade separately use a disposable copy of the pre-004 schema with synthetic words, apply [004](../src/server/VocabularyTrainer.Database/Migrations/004_training_reviews.sql) and compare word count and algorithm parameters before and after. On the user's database the migration is already applied. Do not run it there again.
4. Connect a local SMTP receiver such as Mailpit. Switch off forwarding outside. Only in the stand process set `ConnectionStrings__Default`, a temporary `Jwt__SigningKey` of at least 32 bytes and `Smtp` settings per the [reference](../docs/assistant/authentication.md). Check stand addresses before the first request. Do not put secrets, codes, tokens, real users' addresses and authorization headers into the report, logs and snapshots.
5. Build the projects separately. The example below is for free port 5187. For WinForms use the same base URL without the `/api` suffix. In a separate terminal start the exe from the build copy. For manual HTTP requests use OpenAPI and any local HTTP client without cloud sync.

```powershell
dotnet build src/server/VocabularyTrainer.Api -c Release
dotnet build src/clients/windows/VocabularyTrainer.WinForms -c Release
dotnet run --project src/server/VocabularyTrainer.Api -c Release --no-build --no-launch-profile -- --urls http://127.0.0.1:5187
```

6. Through A02 prepare two users A and B with different addresses in the example.com domain. For A create two independent sign-ins A1 and A2 with different `client.clientType` and separate stores. B serves as the isolation control. For destructive scenarios issue new sessions and use separate data. After a successful refresh replace both tokens. Present an old refresh again only in S02.
7. Through D01 and W01 prepare decks D1 (WeightBased) and D2 (Sm2) for A and a separate DB for B. At least three new words each in D1 and D2. For paging bring D1 to 11 words. On one card keep two translations, an explanation and a mnemonic. Save resource IDs, initial progress and UTC time. For races open two independent request windows, send at once and save both results. If parallelism is not confirmed, note it.
8. All paths below are relative to `/api/v1`. Check error codes by the `code` field, not the text. Check content by a repeated GET and, where stated, by reading the test database. Rule out the influence of the common request limit on other scenarios. Record the effective `Auth` and `Jwt` parameters. Intervals may be shortened only on a separate stand.

## Run order

Start with B01 and A01. Do A02, D01 and W01 right while preparing data and record results at once. Before B04 give a first grade in A per T02. Other P0 checks may be grouped by section. Run password reset, blocking and revocation scenarios last in the group or on a separate pair of accounts. Restore initial conditions before P1. For U01 use a new user.

## B. Build, contracts and isolation

| ID | Priority | Actions | Expected result |
| --- | --- | --- | --- |
| B01 | P0 | Build, start API and WinForms, check the content of the client output folder and data state after 004. | Both builds succeed. No new warnings. The client does without Application, Domain, DataAccess and EF. The TrainingReviews table is available, data before the update kept. |
| B02 | P1 | Run the commands below at the root. Compare hashes, generate the SDK into a temporary folder. Check authorization, editing and review operations. | Hashes equal, only v1 in paths, generation succeeds. The SDK has word PUT, grade is required, reviewId optional. Without Node.js or package access note the SDK blockage separately. |
| B03 | P1 | Compare GET algorithms, decks, words/paged and training/candidates by both prefixes. Add a word through the old route and read it by v1. | Same statuses and compatible fields. Location of the created word resolves. For the selection compare fields and limits; random card order may differ. |
| B04 | P0 | With B's token request, change and delete A's word and deck, send a grade for A's card and request its scope. Pass an extra userId of A in B's request. | Access to others' objects rejected or the selection empty. No A data in B's output, no changes in A, history or progress. userId does not switch the owner. |

```powershell
$reviewDir = Join-Path $env:TEMP ([guid]::NewGuid().ToString())
New-Item -ItemType Directory -Path $reviewDir
$snapshot = Join-Path $reviewDir 'api.json'
dotnet VocabularyTrainer.Api/bin/Release/net10.0/VocabularyTrainer.Api.dll --export-openapi $snapshot
(Get-FileHash $snapshot).Hash -eq (Get-FileHash openapi-v1.json).Hash
./tools/generate-sdk.ps1 -SkipExport -OutputDirectory (Join-Path $reviewDir 'sdk')
```

## A. Sign-in, codes and account

| ID | Priority | Actions | Expected result |
| --- | --- | --- | --- |
| A01 | P0 | Without a token request me, words, decks, algorithms, training/candidates. Sign in with a wrong password. Call POST auth/external/unknown with a filled body. | Protected operations and wrong sign-in give 401. An unknown provider gives 400. No stack, SQL or secrets in responses. |
| A02 | P0 | POST auth/codes with channel=email, target and purpose=Register. Enter one wrong code, then the right one through auth/register. Sign in through auth/login with different email case. Repeat the registration code request for the taken address. | 202 and one letter, 400, then 200 with account and token pair. Repeat sign-in opens the same profile. A taken address gives 409. |
| A03 | P0 | On fresh data check an expired code, another address, another purpose and reuse. Send two register requests with one valid code at once. | Wrong codes are refused without creating an account. At most one of two requests succeeds, one account and one identity. No 500. |
| A04 | P1 | Two codes requests for a fresh address at once. Then check repeating before cooldown, the hourly issue limit and a right entry after exhausting wrong attempts. Separately exhaust the IP limit on the stand. | In the race one letter and one 202, the second 429 with auth.code_rate_limited. After exhausting limits 429. The sign-in IP limit does not block refresh and logout. |
| A05 | P1 | Stop the local SMTP, request a code, bring SMTP back and repeat at once. Check VerificationCodes and the API log. | The delivery failure is visible to the caller, the reservation removed, the next request gives 202 without waiting. No code or subject of the code letter in the log. |
| A06 | P0 | Request ResetPassword for a known and an unknown address. For A call auth/password/reset with a valid code, check old and new password, old JWTs and refreshes of both sign-ins. | Both requests 202, a letter only to the known address. Reset 204. Only the new password works, old sessions give 401. B keeps working. |
| A07 | P1 | PUT me with a new name, check GET me in the second client. Request me/identities/codes for a free address from A, try to link through B, then through A. Try linking a taken address. | Name saved. Another's code rejected with 400, A links the address. A taken address gives 409. Accounts not merged. |
| A08 | P0 | Sign in by A's new address. DELETE me/identities/{id} for it. Repeat the sign-in, then delete the last remaining identity. | Sign-in by the extra address first opens A, after deletion gives 401. The last identity is protected, 400. The main sign-in works. |
| A09 | P0 | In A1 call POST me/password first with a wrong, then the right current password. Omit the obsolete field currentRefreshToken. Check both sessions and password sign-in. | On 400 nothing changes. On success A1 keeps access and refresh, A2 gets 401 for both tokens. The old password no longer works. |

## S. Sessions and restore

For S01–S04 work with HTTP directly without automatic refresh. For S05–S10 use WinForms and the real ApiClient. Count requests by the stand log without bodies and headers. An interactive console in one client scope is acceptable for SDK work.

| ID | Priority | Actions | Expected result |
| --- | --- | --- | --- |
| S01 | P0 | POST auth/refresh from A1. Check the old and new JWT through GET me, check A2. Then auth/logout for the new pair of A1 and repeat requests. | Refresh 200, old JWT 401 at once, new 200. After logout 204 both tokens of A1 are rejected. A2 keeps working. |
| S02 | P0 | Finish a refresh of A1. After the response repeat the used refresh. Check the fresh pair of A1, A2 and B. | Repeat 401. All sessions of A revoked, the fresh one included. B works. |
| S03 | P0 | POST me/sessions/revoke from A1. Check JWT and refresh of both clients of A at once, then sign in anew. | 204, both sign-ins lost access, a new sign-in works. B works. |
| S04 | P0 | Only in the test database block A through Users.IsBlocked. Check a request, sign-in and refresh. Restore the initial state. | All three are rejected with 401 without waiting for JWT expiry. |
| S05 | P0 | Sign in to WinForms, close the window without signing out, restart. Then repeat after ordinary sign-out and sign-out everywhere. | After closing the same profile is restored without a password. After each kind of sign-out the sign-in form stays, on the next start too. |
| S06 | P0 | Stop the API after closing an application with a saved session. Start WinForms, bring the API back and choose Retry. Repeat with Cancel. | A connection failure does not erase the token. Retry opens the former account. Cancel allows manual sign-in. No restart loop. |
| S07 | P1 | Check separately a missing file, a damaged copy of session.dat, an expired and a revoked refresh. After each scenario sign in anew and restart. | Sign-in is shown without a crash. Old data does not authorize the user. The new sign-in is saved and restored. |
| S08 | P0 | Wait for a successful sign-in with a long-lived JWT. Restart the stand with another temporary key and the same database. From one scope request the identity list six times at once. In a separate run repeat the key change before PUT me. | Six successful responses and one extra refresh. PUT repeats once with the same body and updates the right profile. Check the number of rotations after sign-in. |
| S09 | P1 | In two instances of one test profile open A, then sign in as B in the second. In the first call a name change after a refresh is needed. Restart the second. | A's request is not executed as B, B's name unchanged. The first instance does not overwrite B's token. The file lock is released. |
| S10 | P1 | Check refresh before JWT expiry. In a separate run through the local stand return 401 also on the retry of a protected request after a successful refresh. If an old build is available, check the move from a JWT without sid. | Near expiry the client refreshes. After a second 401 no endless retries, the current session ends. An old JWT is replaced through a valid refresh. |

## D. Decks

| ID | Priority | Actions | Expected result |
| --- | --- | --- | --- |
| D01 | P0 | GET algorithms. Create D1 without algorithmCode and D2 with Sm2 through POST decks. Get both by ID and in WinForms. | The catalogue has both algorithms. Creation 201. D1 has WeightBased. Names, languages and codes match. |
| D02 | P1 | Create a duplicate of A's name, the same name for B, an empty name and an unknown algorithm. Rename a deck to a taken name. | Duplicates for A give 409 deck.already_exists. For B the name is available. Invalid data gives 400, an unknown algorithm deck.unknown_algorithm. |
| D03 | P0 | After W01 change language and name of D1 through PUT decks/{id}. Reread the list and full cards. Repeat with a certain name conflict and another language. | On 204 the deck and all its words are updated. On a conflict no partial changes. D2 unchanged. |
| D04 | P0 | On a separate account leave two empty decks and delete both at once. Then delete the remaining one and try to delete it from B. | One 204, one 409 deck.last_remaining. A repeat from the owner 409. B has no access. Exactly one deck remains. |

## W. Words and editing

Example body of POST words. Replace 42 with your deck ID. Entry kind 0 is translation, 1 explanation, 2 mnemonic.

```json
{
  "deckId": 42,
  "value": "café",
  "translations": [
    { "text": "кафе", "kind": 0 },
    { "text": "кофейня", "kind": 0 },
    { "text": "место встречи", "kind": 1 },
    { "text": "запомнить по вывеске", "kind": 2 }
  ]
}
```

| ID | Priority | Actions | Expected result |
| --- | --- | --- | --- |
| W01 | P0 | Create the example, then the variant " CAFE " in the same and another deck. Get words/paged and words/{id}. | 201, a duplicate in D1 gives 409 word.already_exists, in D2 it is allowed. The page shows «кафе», the detail card has all four entries. |
| W02 | P1 | On create and change pass an empty word, empty entry text, 501 characters in a translation, an unknown kind, only an explanation without a translation. | 400, data unchanged. For a list with an explanation only: word.translation_required. |
| W03 | P1 | On 11 words of D1 GET words/paged with deckId, pageSize=10 and page=1,2. Check search by the second translation, language and date filters, sorting both ways. Check page=0, pageSize=0,1,200,201. | 10 and 1 rows, totalCount=11, totalPages=2, correct navigation flags. No gaps or duplicates. Search finds the full record. Bounds 1 and 200 allowed, the other listed invalid values give 400. |
| W04 | P0 | First give a grade per T02. Take dateModified from GET words/{id} without conversion. PUT the same ID with value, full translations and expectedDateModified. Replace the first translation and remove one hint. | 204. Version changed. ID, dateAdded, progress and history kept. A repeated GET shows the new list and main translation exactly. |
| W05 | P0 | Open a word in WinForms, save another version from a second client. Save the old one in the first. Separately send a PUT without expectedDateModified. | A stale PUT gives 409 word.stale. The UI reports the conflict and rereads the list. The winning version is kept. Without a version 400. |
| W06 | P0 | For a separate word with history cancel editing, then confirm deletion. Check GET, training selection and SQL. | Cancel does not change the word. After 204 reading gives 404. No card, its translations, progress or history rows. Neighbouring words intact. |

## T. Training and resending an answer

For POST training/review/{wordId} pass deckId, grade and a fresh reviewId as a UUID. Grade values: Again 0, Hard 1, Good 2, Easy 3. For a repeat copy the whole original body. For a new answer use a new UUID.

| ID | Priority | Actions | Expected result |
| --- | --- | --- | --- |
| T01 | P0 | Take exactly two non-empty decks with available cards. GET training/candidates with scope=D1 (numeric ID), all and without scope. With all set limit=2. Check 0, 1, 200, 201 and a wrong scope. | One deck returns only its words. With all and two available decks one card of each, order arbitrary. Without scope the rules of all apply. Limit 1–200, invalid requests give 400. |
| T02 | P0 | On a new WeightBased card compare supportedGrades with GET training/supported-grades?deckId={id}. Give Again, then Good. Check bounds by repeated answers with different UUIDs. | 0 and 2 are available. Each 204 adds a history record. The first Again gives weight 1, Good returns 0. Weight stays within 0–10. Weight 5 is used when selecting new words. |
| T03 | P0 | In Sm2 check four grades. Give Good on a new card and check it is absent from available ones. Only in the test database move NextDueAt into the past. Repeat Good, then Again when due. | After Good intervals 1 and 6 days. A future card is excluded, an overdue one available. Again resets Repetitions, raises Lapses by 1, interval 1 day. EaseFactor not below 1.30. |
| T04 | P1 | Keep D1's weight, switch D1 to Sm2, grade and return WeightBased. Send Hard for WeightBased, omit grade, pass an unknown grade, an empty UUID and a wrong word/deck pair. | The old weight and separate Sm2 state kept. An unsupported grade gives 400 training.invalid_grade. A missing grade, unknown grade and zero UUID give 400. Another's pair gives 404. Errors change no state. |
| T05 | P0 | On a fresh word do Again, ignore the response and repeat with the same UUID. On another new word send identical requests at once. | In both variants successful requests give 204. Exactly one record and one weight change per word. |
| T06 | P0 | Repeat the UUID from T05 with another valid grade and with another word of A. Then use this UUID in B for its own card. | For A both conflicts give 409 training.review_conflict without changing progress. B may use the UUID independently. |
| T07 | P0 | Send two Agains at once on one new word with different UUIDs. Separately give one UUID to two different new words of A at once. | In the first case two records and weight 2. In the second one 204 and one 409. The loser has no weight or history changes, partial records included. |
| T08 | P1 | Send Again twice without reviewId by the old route. Through WinForms on a new card interrupt receiving the response after the grade is committed and repeat the same grade on the same card. | Old requests create two records with different IDs. A repeat through the client uses one UUID, progress changed once. If the response cannot be interrupted after writing, mark the second part BLOCKED. |

For W04, W06 and T compare values before and after. Example reading on a test stand only; put the word ID instead of 42.

```sql
DECLARE @wordId int = 42;
SELECT ID, DeckId, DateAdded, DateModified FROM dbo.Words WHERE ID = @wordId;
SELECT Kind, [Text] FROM dbo.WordTranslations WHERE WordId = @wordId ORDER BY ID;
SELECT Weight FROM dbo.WordWeightBasedParams WHERE WordId = @wordId;
SELECT Repetitions, IntervalDays, EaseFactor, Lapses, LastReviewedAt, NextDueAt
FROM dbo.WordSm2Params WHERE WordId = @wordId;
SELECT UserId, ReviewId, DeckId, AlgorithmCode, Grade, ReviewedAt
FROM dbo.TrainingReviews WHERE WordId = @wordId ORDER BY ID;
```

## U. Interactive WinForms run

| ID | Priority | Actions | Expected result |
| --- | --- | --- | --- |
| U01 | P0 | From scratch do registration through a local letter, sign-in, deck creation, adding, search and editing a word, training, name change and sign-out. Check changes through HTTP of a second client. | The whole chain works without editing the database by hand. The server reflects changes. Training shows the grades of the current card. After sign-out A's data is unavailable until sign-in. |
| U02 | P0 | In Forgot password enter mismatching passwords, fix, finish the reset. On a slow response click sign-in twice. On a word edit error fix the input, then cancel. | A mismatch sends no reset. After success the sign-in form has the address and no password, reset secret fields cleared. No double send and no hang. Fixable input kept until cancel. |
| U03 | P1 | For every cell of the matrix below check opening, minimum and normal size, Tab, mouse, tooltips, long text, an error and availability of the main button. | Captions and dates readable, no overlap. Scrolling reaches the buttons. The action can be completed and cancelled. |
| U04 | P1 | On two physical monitors with different DPI move the main window and an open editor with unsaved text back and forth three times. Repeat with the sign-in form. Record the real pair of scales. | Sizes recalculate without accumulating distortion, input and selected tab kept. With one monitor mark BLOCKED. State emulation separately. |

Fill every cell of U03. When a scale is unavailable record the reason. Changing settings of the user's working computer is not required. Use a dedicated VM or stand.

| State | 100% / 96 | 125% / 120 | 150% / 144 | 200% / 192 |
| --- | --- | --- | --- | --- |
| Sign in | — | — | — | — |
| Create account | — | — | — | — |
| Forgot password | — | — | — | — |
| Train yourself | — | — | — | — |
| Add new words | — | — | — | — |
| My decks | — | — | — | — |
| My words | — | — | — | — |
| Account | — | — | — | — |
| Add deck | — | — | — | — |
| Edit word | — | — | — | — |

## Report form and acceptance rules

1. State revision, presence of uncommitted changes, environment, configuration without secrets, versions, date and the way DPI was checked. Give final counts of P0 and P1 by status, attach the filled matrix.
2. Fill a row for every ID. **PASS** means the expectation is confirmed, **FAIL** a reproducible discrepancy, **BLOCKED** an unavailable condition with the reason, **NOT RUN** not run. Split a mixed result into sub-items. Do not put PASS without proof.

| ID | Status | Fact, HTTP and code | Evidence or reason | Defect |
| --- | --- | --- | --- | --- |
| … | … | … | … | … |

3. For every defect state impact, preconditions, minimal steps, expected and actual behaviour, frequency, data before and after, a safe log fragment or snapshot. Highlight at once access to others' data, loss of progress, double counting of a grade and access kept after revocation.
4. Give a conclusion for every AC. Full acceptance is possible with PASS of all related cases. On FAIL list defects. On BLOCKED or NOT RUN name the gaps and conditions of a repeat check. State separately whether all of P0 passed.
5. Stop only processes created for the run, remove temporary stand data after recording results. Compare the working tree before and after. Hand over the report and anonymized evidence without product changes.
