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
GO
CREATE INDEX IX_PronunciationRequests_Claim
    ON dbo.PronunciationRequests (Status, NextAttemptUtc, LeaseExpiresUtc, WordId);
