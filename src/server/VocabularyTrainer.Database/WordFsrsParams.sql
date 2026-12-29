CREATE TABLE [dbo].[WordFsrsParams]
(
	[WordId]         [int] NOT NULL FOREIGN KEY REFERENCES Words(ID) ON DELETE CASCADE,
	[TargetKind] [int] NOT NULL CONSTRAINT [DF_WordFsrsParams_TargetKind] DEFAULT 0,
	[Stability]      FLOAT NOT NULL,
	[Difficulty]     FLOAT NOT NULL,
	[Lapses]         [int] NOT NULL,
	[LastReviewedAt] [datetime2] NULL,
	[NextDueAt]      [datetime2] NULL,
	CONSTRAINT [PK_WordFsrsParams] PRIMARY KEY ([WordId], [TargetKind])
)
GO

CREATE INDEX IX_WordFsrsParams_NextDueAt ON [dbo].[WordFsrsParams] ([NextDueAt]);
