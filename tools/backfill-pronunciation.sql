-- Run manually against the intended SQL Server database after migration 008.
-- Existing active and deferred requests are left to the regular worker.
SET NOCOUNT ON;
SET XACT_ABORT ON;

DECLARE @lastId int = 0, @batchSize int = 100, @rows int = 1;
DECLARE @inserted int = 0, @retried int = 0;
DECLARE @batch table (WordId int NOT NULL PRIMARY KEY, IsSupported bit NOT NULL);

WHILE @rows > 0
BEGIN
    DELETE FROM @batch;
    BEGIN TRANSACTION;

    INSERT @batch (WordId, IsSupported)
    SELECT TOP (@batchSize) w.ID,
        CASE WHEN LOWER(LTRIM(RTRIM(w.LanguageCode))) IN ('en', 'en-us', 'en-gb', 'es', 'es-es', 'ru', 'ru-ru', 'de', 'de-de')
            THEN 1 ELSE 0 END
    FROM dbo.Words AS w WITH (UPDLOCK, HOLDLOCK)
    WHERE w.ID > @lastId
    ORDER BY w.ID;

    SET @rows = @@ROWCOUNT;
    IF @rows > 0
    BEGIN
        SELECT @lastId = MAX(WordId) FROM @batch;

        INSERT dbo.PronunciationRequests (WordId, Status)
        SELECT b.WordId, 0
        FROM @batch AS b
        WHERE b.IsSupported = 1 AND NOT EXISTS
        (
            SELECT 1 FROM dbo.PronunciationRequests AS r WITH (UPDLOCK, HOLDLOCK)
            WHERE r.WordId = b.WordId
        );
        SET @inserted += @@ROWCOUNT;

        UPDATE r
        SET Revision = r.Revision + 1, DesiredKey = NULL, Status = 0,
            AttemptCount = 0, NextAttemptUtc = NULL, LastErrorCode = NULL,
            UpdatedUtc = SYSUTCDATETIME()
        FROM dbo.PronunciationRequests AS r
        INNER JOIN @batch AS b ON b.WordId = r.WordId
        WHERE b.IsSupported = 1 AND (r.Status = 3
           OR (r.Status = 2 AND NOT EXISTS
           (
               SELECT 1 FROM dbo.PronunciationAssets AS a
               WHERE a.CacheKey = r.DesiredKey AND a.Status = 2
           )));
        SET @retried += @@ROWCOUNT;
    END;

    COMMIT TRANSACTION;
END;

SELECT @inserted AS RequestsAdded, @retried AS RequestsRetried;
