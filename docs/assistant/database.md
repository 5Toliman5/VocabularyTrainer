# Database reference

## Database

SQL Server only. The connection string is the `ConnectionStrings:Default` secret (see [authentication and secrets](authentication.md)); never put credentials into tracked files, documentation or output.

Migration 008 adds shared pronunciation assets and per-word generation requests; the owner applied it to the local database. See [pronunciation](pronunciation.md).

Schema is **DB-first**: edit the `.sql` files in `src/server/VocabularyTrainer.Database/` to keep the SSDT project in sync with the live schema, and write a corresponding migration script in `src/server/VocabularyTrainer.Database/Migrations/<NNN_description>.sql` that can be run against the existing database.

### Key tables and relationships

- `TrainingReviews` (unique `UserId, ReviewId`, FK `WordId → Words ON DELETE CASCADE`, DictionaryId, AlgorithmCode, Grade, ReviewedAt). Requires migration 004. `PreviousState` (undo) and `Dictionaries.NewWordsPerDay` (default 20) require migration 006. `Dictionaries.CardBack` (nullable, the back a deck wears) requires migration 007.

- `Users` (PK `ID`, `DisplayName`, `PasswordHash` NULL, `CreatedAt`, `IsBlocked`).
- `UserIdentities` (PK `ID`, FK `UserId → Users ON DELETE CASCADE`, unique `(Provider, ProviderKey)`).
- `RefreshTokens` (PK `ID`, FK `UserId → Users ON DELETE CASCADE`, unique `TokenHash binary(32)`, `RevokedAt`, `ReplacedById`).
- `VerificationCodes` (PK `ID`, `Channel`, `Target`, `Purpose`, `CodeHash binary(32)`, `ExpiresAt`, `AttemptCount`, `ConsumedAt`).
- `Algorithms` (PK `ID`, unique `Code`). Lookup table; rows are auto-seeded by the API on startup from the in-process algorithm registry.
- `Dictionaries` (PK `ID`, FK `UserId → Users`, FK `AlgorithmId → Algorithms`, unique `(UserId, Name)`, `LanguageCode`).
- `Words` (PK `ID`, FK `UserId → Users`, FK `DictionaryId → Dictionaries`, `Value`, `NormalizedText`, `LanguageCode`, `DateAdded`, `DateModified`, unique `(UserId, DictionaryId, NormalizedText)`). Words are now **per-user** — there is no global word table and no `UserWords` junction. There is no `Notes` column — explanations and mnemonics live as separate `WordTranslations` rows with the appropriate `Kind`.
- `WordTranslations` (PK `ID`, FK `WordId → Words ON DELETE CASCADE`, `Text`, `Kind` enum: `Translation`/`Explanation`/`Mnemonic`). One word can have multiple translations or hint rows; the first `Translation` is treated as the primary translation in UI.
- `WordWeightBasedParams` (PK/FK `WordId → Words ON DELETE CASCADE`, `Weight`).
- `WordSm2Params` (PK/FK `WordId → Words ON DELETE CASCADE`, SM-2 fields).
