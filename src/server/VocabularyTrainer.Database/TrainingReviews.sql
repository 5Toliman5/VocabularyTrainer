CREATE TABLE [dbo].[TrainingReviews]
(
	[ID] BIGINT IDENTITY NOT NULL PRIMARY KEY,
	[UserId] INT NOT NULL REFERENCES [dbo].[Users]([ID]),
	[ReviewId] UNIQUEIDENTIFIER NOT NULL,
	[WordId] INT NOT NULL REFERENCES [dbo].[Words]([ID]) ON DELETE CASCADE,
	[DictionaryId] INT NOT NULL,
	[AlgorithmCode] NVARCHAR(20) NOT NULL,
	[Grade] INT NOT NULL,
	[ReviewedAt] DATETIME2 NOT NULL,
	[PreviousState] NVARCHAR(400) NULL,
	[TargetKind] INT NULL,
	[AnswerShown] BIT NULL,
	[GradeSource] INT NULL,
	[ContentDate] DATETIME2 NULL,
	CONSTRAINT [UQ_TrainingReviews_User_Review] UNIQUE ([UserId], [ReviewId])
);
GO

CREATE INDEX [IX_TrainingReviews_Word_Time] ON [dbo].[TrainingReviews] ([WordId], [ReviewedAt]);
GO

CREATE INDEX [IX_TrainingReviews_User_Time] ON [dbo].[TrainingReviews] ([UserId], [ReviewedAt]);
