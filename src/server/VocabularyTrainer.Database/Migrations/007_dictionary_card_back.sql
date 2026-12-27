SET XACT_ABORT ON;
BEGIN TRANSACTION;

IF COL_LENGTH(N'dbo.Dictionaries', N'CardBack') IS NULL
	ALTER TABLE [dbo].[Dictionaries] ADD [CardBack] INT NULL;

IF OBJECT_ID(N'dbo.CK_Dictionaries_CardBack', N'C') IS NULL
	EXEC(N'ALTER TABLE [dbo].[Dictionaries] ADD CONSTRAINT [CK_Dictionaries_CardBack]
		CHECK ([CardBack] IS NULL OR [CardBack] >= 0)');

COMMIT TRANSACTION;
