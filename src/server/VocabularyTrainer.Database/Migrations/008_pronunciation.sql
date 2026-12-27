SET XACT_ABORT ON;
BEGIN TRANSACTION;

IF OBJECT_ID(N'dbo.PronunciationAssets', N'U') IS NULL
BEGIN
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
END;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.PronunciationAssets') AND name = N'IX_PronunciationAssets_Cleanup')
BEGIN
CREATE INDEX IX_PronunciationAssets_Cleanup
    ON dbo.PronunciationAssets (Status, LastAccessUtc);
END;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.PronunciationAssets') AND name = N'IX_PronunciationAssets_Stale')
BEGIN
	CREATE INDEX IX_PronunciationAssets_Stale ON dbo.PronunciationAssets (Status, UpdatedUtc);
END;
IF OBJECT_ID(N'dbo.PronunciationRequests', N'U') IS NULL
BEGIN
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
END;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.PronunciationRequests') AND name = N'IX_PronunciationRequests_Claim')
BEGIN
CREATE INDEX IX_PronunciationRequests_Claim
    ON dbo.PronunciationRequests (Status, NextAttemptUtc, LeaseExpiresUtc, WordId);
END;

COMMIT TRANSACTION;
