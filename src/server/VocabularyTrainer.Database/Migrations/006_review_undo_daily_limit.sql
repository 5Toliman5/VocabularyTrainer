SET XACT_ABORT ON;
BEGIN TRANSACTION;

IF COL_LENGTH(N'dbo.TrainingReviews', N'PreviousState') IS NULL
	ALTER TABLE [dbo].[TrainingReviews] ADD [PreviousState] NVARCHAR(400) NULL;

IF COL_LENGTH(N'dbo.Dictionaries', N'NewWordsPerDay') IS NULL
	ALTER TABLE [dbo].[Dictionaries] ADD [NewWordsPerDay] INT NOT NULL
		CONSTRAINT [DF_Dictionaries_NewWordsPerDay] DEFAULT 20;

IF OBJECT_ID(N'dbo.CK_Dictionaries_NewWordsPerDay', N'C') IS NULL
	EXEC(N'ALTER TABLE [dbo].[Dictionaries] ADD CONSTRAINT [CK_Dictionaries_NewWordsPerDay]
		CHECK ([NewWordsPerDay] BETWEEN 0 AND 1000)');

COMMIT TRANSACTION;
