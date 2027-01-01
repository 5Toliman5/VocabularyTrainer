# Draft schema of shared pronunciation audio

This is the schema of the implemented migration 008 and the SSDT project. The migration was checked in SQL Server through Testcontainers and applied by the owner to the local database. Behaviour is described in the [specification](../../specs/pronunciation-backend.md).

## Relations

```mermaid
erDiagram
    Words ||--o| PronunciationRequests : "durable request, cascades on delete"
    PronunciationRequests }o..o| PronunciationAssets : "resolved identity, no foreign key"
    PronunciationAssets {
        binary32 CacheKey PK
        varbinary IdentityBytes
        varbinary WavData
        tinyint Status
        uniqueidentifier LeaseToken
        datetime2 LeaseExpiresUtc
    }
```

`Words` stays a personal table. A request is bound to the owner's word and deleted with it by cascade. Audio is stored separately, belongs to no particular user and is not deleted when one card is deleted. There is no FK between the tables: the link to an asset is computed from the **current** text and language after the owner check; one audio row may serve many users. A temporary request is no permission to read audio and does not let a client address an asset directly.

## DDL draft

Types, sizes and constraints below reflect migration 008. SQL Server in Testcontainers checked its repeated run and concurrent operations; SSDT was not built separately through Visual Studio. The fragment is for overview; apply the separate migration.

```sql
CREATE TABLE dbo.PronunciationAssets
(
    CacheKey binary(32) NOT NULL,
    IdentityBytes varbinary(4096) NOT NULL,
    Locale varchar(10) NOT NULL,
    Engine varchar(32) NOT NULL,
    Voice nvarchar(128) NOT NULL,
    ModelVersion nvarchar(128) NOT NULL,
    OutputProfile varchar(64) NOT NULL,
    Status tinyint NOT NULL,
    WavData varbinary(max) NULL,
    AttemptCount tinyint NOT NULL
        CONSTRAINT DF_PronunciationAssets_Attempts DEFAULT (0),
    NextAttemptUtc datetime2(7) NULL,
    LeaseToken uniqueidentifier NULL,
    LeaseExpiresUtc datetime2(7) NULL,
    LastErrorCode varchar(64) NULL,
    CreatedUtc datetime2(7) NOT NULL
        CONSTRAINT DF_PronunciationAssets_Created DEFAULT SYSUTCDATETIME(),
    UpdatedUtc datetime2(7) NOT NULL
        CONSTRAINT DF_PronunciationAssets_Updated DEFAULT SYSUTCDATETIME(),
    LastAccessUtc datetime2(7) NOT NULL
        CONSTRAINT DF_PronunciationAssets_Access DEFAULT SYSUTCDATETIME(),
    CONSTRAINT PK_PronunciationAssets PRIMARY KEY (CacheKey),
    CONSTRAINT CK_PronunciationAssets_Identity
        CHECK (DATALENGTH(IdentityBytes) BETWEEN 1 AND 4096),
    CONSTRAINT CK_PronunciationAssets_Status
        CHECK (Status IN (0, 1, 2, 3, 4)),
    CONSTRAINT CK_PronunciationAssets_Audio CHECK
    (
        (Status = 2 AND WavData IS NOT NULL AND DATALENGTH(WavData) BETWEEN 44 AND 2000000)
        OR (Status <> 2 AND WavData IS NULL)
    ),
    CONSTRAINT CK_PronunciationAssets_Lease CHECK
    (
        (Status = 1 AND LeaseToken IS NOT NULL AND LeaseExpiresUtc IS NOT NULL)
        OR (Status <> 1 AND LeaseToken IS NULL AND LeaseExpiresUtc IS NULL)
    )
);

CREATE INDEX IX_PronunciationAssets_Cleanup
    ON dbo.PronunciationAssets (Status, LastAccessUtc);

CREATE INDEX IX_PronunciationAssets_Stale
    ON dbo.PronunciationAssets (Status, UpdatedUtc);

CREATE TABLE dbo.PronunciationRequests
(
    WordId int NOT NULL,
    Revision bigint NOT NULL CONSTRAINT DF_PronunciationRequests_Revision DEFAULT (1),
    DesiredKey binary(32) NULL,
    Status tinyint NOT NULL,
    AttemptCount tinyint NOT NULL
        CONSTRAINT DF_PronunciationRequests_Attempts DEFAULT (0),
    NextAttemptUtc datetime2(7) NULL,
    LeaseToken uniqueidentifier NULL,
    LeaseExpiresUtc datetime2(7) NULL,
    LastErrorCode varchar(64) NULL,
    CreatedUtc datetime2(7) NOT NULL
        CONSTRAINT DF_PronunciationRequests_Created DEFAULT SYSUTCDATETIME(),
    UpdatedUtc datetime2(7) NOT NULL
        CONSTRAINT DF_PronunciationRequests_Updated DEFAULT SYSUTCDATETIME(),
    CONSTRAINT PK_PronunciationRequests PRIMARY KEY (WordId),
    CONSTRAINT FK_PronunciationRequests_Words FOREIGN KEY (WordId)
        REFERENCES dbo.Words(ID) ON DELETE CASCADE,
    CONSTRAINT CK_PronunciationRequests_Revision CHECK (Revision > 0),
    CONSTRAINT CK_PronunciationRequests_Status
        CHECK (Status IN (0, 1, 2, 3, 4)),
    CONSTRAINT CK_PronunciationRequests_Lease CHECK
    (
        (Status = 1 AND LeaseToken IS NOT NULL AND LeaseExpiresUtc IS NOT NULL)
        OR (Status <> 1 AND LeaseToken IS NULL AND LeaseExpiresUtc IS NULL)
    )
);

CREATE INDEX IX_PronunciationRequests_Claim
    ON dbo.PronunciationRequests (Status, NextAttemptUtc, LeaseExpiresUtc, WordId);
```

Values of `PronunciationAssets.Status`: `0` waiting for generation; `1` in progress with a lease; `2` ready; `3` error after limited attempts; `4` source temporarily unavailable. `PronunciationRequests.Status`: `0` waiting; `1` processing; `2` completed; `3` language not set or not supported; `4` waiting for a retry or attempts exhausted. Transition details and `LastErrorCode` for every state are set by the application; SQL CHECK limits the allowed values and the consistency of lease and audio data.

`IdentityBytes` is the canonical sequence from the specification, **containing the source text**; it is stored with the result so that a digest match is not considered sufficient without comparing the exact bytes. The comparison must take length into account and not depend on a case-insensitive SQL collation or its handling of spaces. Maximum length is checked before writing. Locale, engine and voice name, model version and profile duplicate parts of the sequence for diagnostics and control; a mismatch is forbidden by the writing logic. Audio is available only through the authorized path from a word, not by digest. Both digest and identity may reveal word content, so they do not go into user errors and logs.

`DesiredKey` in a request is the last resolved identity, not an FK, and may be NULL while the worker has not yet resolved language and voice. On the first read of an old word or a change of language or text the server may idempotently enqueue a request; a repeated GET for the same key must not reset an active lease. When the key or the word changes, revision increases and new work cannot be marked complete by the old worker. Before saving a result and before marking a request, the worker does a conditional update by lease token, deadline and revision where applicable. A time check without the token is not enough after a re-lease.

## Atomicity and concurrency

- Adding `Words` and creating a request are one SQL transaction. Generation starts only after commit and does not hold that transaction. An unavailable engine error does not roll back the created word.
- Inserting an asset is protected by the PK `CacheKey`. A losing concurrent insert rereads the row and checks the exact `IdentityBytes`; it does not try to "fix" a mismatch. The checked key covers voice and version.
- Claiming the next request and leasing an asset are short atomic SQL operations with fencing tokens; synthesis runs outside a transaction. On node failure an expired lease can be issued again. Repeated computation after lease expiry is possible, but publication by a stale owner is not allowed; strict exactly-once execution is not promised.
- Cleanup of ready assets not read for 30 days and of old unfinished or failed rows runs in limited batches; under concurrent read and delete a request either gets a fully read WAV or correctly enqueues the work again. Checks of RCSI, concurrency, recovery and state boundaries on a real SQL Server in Testcontainers are mandatory.
- Saved audio may outlive the deletion of the last card; the row becomes a cleanup candidate 30 days after last use and may live longer if cleanup is delayed. This is a deliberate consequence of shared reuse and must be reflected in the storage policy before publication. The licence of the used result and production use of Silero are not settled before release.
