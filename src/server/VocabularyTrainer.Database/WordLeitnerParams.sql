CREATE TABLE [dbo].[WordLeitnerParams]
(
	[WordId]     [int] NOT NULL FOREIGN KEY REFERENCES Words(ID) ON DELETE CASCADE,
	[TargetKind] [int] NOT NULL CONSTRAINT [DF_WordLeitnerParams_TargetKind] DEFAULT 0,
	[Level]      [int] NOT NULL CONSTRAINT [CK_WordLeitnerParams_Level] CHECK ([Level] BETWEEN 1 AND 5),
	[NextDueAt]  [datetime2] NOT NULL,
	CONSTRAINT [PK_WordLeitnerParams] PRIMARY KEY ([WordId], [TargetKind])
)
GO

CREATE INDEX IX_WordLeitnerParams_NextDueAt ON [dbo].[WordLeitnerParams] ([NextDueAt]);
