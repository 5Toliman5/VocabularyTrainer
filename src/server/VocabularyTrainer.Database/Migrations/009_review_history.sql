SET XACT_ABORT ON;
BEGIN TRANSACTION;

IF COL_LENGTH(N'dbo.TrainingReviews', N'TargetKind') IS NULL
	ALTER TABLE [dbo].[TrainingReviews] ADD [TargetKind] INT NULL;

IF COL_LENGTH(N'dbo.TrainingReviews', N'AnswerShown') IS NULL
	ALTER TABLE [dbo].[TrainingReviews] ADD [AnswerShown] BIT NULL;

IF COL_LENGTH(N'dbo.TrainingReviews', N'GradeSource') IS NULL
	ALTER TABLE [dbo].[TrainingReviews] ADD [GradeSource] INT NULL;

IF COL_LENGTH(N'dbo.TrainingReviews', N'ContentDate') IS NULL
	ALTER TABLE [dbo].[TrainingReviews] ADD [ContentDate] DATETIME2 NULL;

COMMIT TRANSACTION;
