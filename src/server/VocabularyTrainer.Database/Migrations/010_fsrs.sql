SET XACT_ABORT ON;
BEGIN TRANSACTION;

IF NOT EXISTS (SELECT 1 FROM dbo.Algorithms WHERE Code = N'Fsrs')
	INSERT INTO dbo.Algorithms (Code) VALUES (N'Fsrs');

IF OBJECT_ID(N'dbo.WordFsrsParams', N'U') IS NULL
BEGIN
	CREATE TABLE [dbo].[WordFsrsParams]
	(
		[WordId]         [int] NOT NULL PRIMARY KEY FOREIGN KEY REFERENCES dbo.Words(ID) ON DELETE CASCADE,
		[Stability]      FLOAT NOT NULL,
		[Difficulty]     FLOAT NOT NULL,
		[Lapses]         [int] NOT NULL,
		[LastReviewedAt] [datetime2] NULL,
		[NextDueAt]      [datetime2] NULL
	);

	CREATE INDEX IX_WordFsrsParams_NextDueAt ON dbo.WordFsrsParams (NextDueAt);
END

COMMIT TRANSACTION;
