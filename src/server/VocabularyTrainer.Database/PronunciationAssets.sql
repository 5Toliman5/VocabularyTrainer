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
GO
CREATE INDEX IX_PronunciationAssets_Cleanup
    ON dbo.PronunciationAssets (Status, LastAccessUtc);
GO
CREATE INDEX IX_PronunciationAssets_Stale ON dbo.PronunciationAssets (Status, UpdatedUtc);
