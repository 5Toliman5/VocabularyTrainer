# Database reference

## Database

There are two databases of one EF model: SQL Server behind the API, and SQLite for the [local mode](../../specs/offline-mode.md). What follows is about SQL Server unless it says otherwise. The connection string is the `ConnectionStrings:Default` secret (see [authentication and secrets](authentication.md)); never put credentials into tracked files, documentation or output.

Migration 008 adds shared pronunciation assets and per-word generation requests; the owner applied it to the local database. See [pronunciation](pronunciation.md).

Schema is **DB-first**: edit the `.sql` files in `src/server/VocabularyTrainer.Database/` to keep the SSDT project in sync with the live schema, and write a corresponding migration script in `src/server/VocabularyTrainer.Database/Migrations/<NNN_description>.sql` that can be run against the existing database.

### SQLite

`DataAccess.Sqlite` adjusts the shared model in `SqliteVocabularyTrainerDbContext`: text collation and search done by .NET (SQLite ignores case only for Latin letters), UTC dates, dates set by the application. After any change of the model add a migration; `LocalTests` fails while it is missing:

```powershell
dotnet tool restore
dotnet dotnet-ef migrations add <Name> --project src/server/VocabularyTrainer.DataAccess.Sqlite
```

`Client.Local` owns the file:

- `vocabulary.db` in the data folder, marked with `PRAGMA application_id`; a foreign, damaged or newer file is refused and left as it is.
- `vocabulary.lock` beside it is held shared by every running client and alone to upgrade or restore.
- Before an upgrade a copy `vocabulary.db.<last applied migration>.bak` is made (three are kept); a restore keeps `vocabulary.db.before-restore.bak`, or `.damaged-<time>` of a file that could not be read.
- Copies are made with the backup API of SQLite, never by copying a live file.

Migrations already in `develop` are never edited. A rule about text or order belongs in both `TextRulesTests` (local and integration): the two databases must answer alike.

### Key tables and relationships

- `TrainingReviews` (unique `UserId, ReviewId`, FK `WordId → Words ON DELETE CASCADE`, DictionaryId, AlgorithmCode, Grade, ReviewedAt). Requires migration 004. `PreviousState` (undo) and `Dictionaries.NewWordsPerDay` (default 20) require migration 006. `Dictionaries.CardBack` (nullable, the back a deck wears) requires migration 007. Migration 009 adds the nullable `TargetKind`, `AnswerShown`, `GradeSource` and `ContentDate` ([spec](../../specs/learning-targets-history.md)).

- `Users` (PK `ID`, `DisplayName`, `PasswordHash` NULL, `CreatedAt`, `IsBlocked`).
- `UserIdentities` (PK `ID`, FK `UserId → Users ON DELETE CASCADE`, unique `(Provider, ProviderKey)`).
- `RefreshTokens` (PK `ID`, FK `UserId → Users ON DELETE CASCADE`, unique `TokenHash binary(32)`, `RevokedAt`, `ReplacedById`).
- `VerificationCodes` (PK `ID`, `Channel`, `Target`, `Purpose`, `CodeHash binary(32)`, `ExpiresAt`, `AttemptCount`, `ConsumedAt`).
- `Algorithms` (PK `ID`, unique `Code`). Lookup table; rows are auto-seeded by the API on startup from the in-process algorithm registry.
- `Dictionaries.TranslationLanguageCode` is nullable; SQL Server migration 015 and the SQLite migration add it. On update, omitted/null preserves it; an empty string clears it.

- `Dictionaries` (PK `ID`, FK `UserId → Users`, FK `AlgorithmId → Algorithms`, unique `(UserId, Name)`, `LanguageCode`).
- `Words` (PK `ID`, FK `UserId → Users`, FK `DictionaryId → Dictionaries`, `Value`, `NormalizedText`, `LanguageCode`, `DateAdded`, `DateModified`, unique `(UserId, DictionaryId, NormalizedText)`). Words are now **per-user** — there is no global word table and no `UserWords` junction. There is no `Notes` column — explanations and mnemonics live as separate `WordTranslations` rows with the appropriate `Kind`.
- `WordTranslations` (PK `ID`, FK `WordId → Words ON DELETE CASCADE`, `Text`, `Kind` enum: `Translation`/`Explanation`/`Mnemonic`). One word can have multiple translations or hint rows; the first `Translation` is treated as the primary translation in UI.
- `WordWeightBasedParams` (PK/FK `WordId → Words ON DELETE CASCADE`, `Weight`).
- `WordFsrsParams` (PK/FK `WordId → Words ON DELETE CASCADE`, FSRS state). Requires migration 010.
- `WordLeitnerParams` (PK/FK `WordId → Words ON DELETE CASCADE`, `Level` 1–5, `NextDueAt`). Requires migration 013.
- `ReminderSettings` (PK/FK `UserId → Users ON DELETE CASCADE`, `Enabled`, `Minutes`, `Days` bit mask). Requires migration 014 ([spec](../../specs/reminders.md)).
- The three state tables are keyed by (`WordId`, `TargetKind`): 0 recognition, 1 listening. Requires migration 011.
