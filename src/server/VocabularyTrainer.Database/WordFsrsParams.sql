CREATE TABLE [dbo].[WordFsrsParams]
(
	[WordId]         [int] NOT NULL PRIMARY KEY FOREIGN KEY REFERENCES Words(ID) ON DELETE CASCADE,
	[Stability]      FLOAT NOT NULL,
	[Difficulty]     FLOAT NOT NULL,
	[Lapses]         [int] NOT NULL,
	[LastReviewedAt] [datetime2] NULL,
	[NextDueAt]      [datetime2] NULL
)
GO

CREATE INDEX IX_WordFsrsParams_NextDueAt ON [dbo].[WordFsrsParams] ([NextDueAt]);
