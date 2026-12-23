SET XACT_ABORT ON;
BEGIN TRANSACTION;

IF COL_LENGTH(N'dbo.Dictionaries', N'ColorRgb') IS NULL
	ALTER TABLE [dbo].[Dictionaries] ADD [ColorRgb] INT NULL;

IF OBJECT_ID(N'dbo.CK_Dictionaries_ColorRgb', N'C') IS NULL
	EXEC(N'ALTER TABLE [dbo].[Dictionaries] ADD CONSTRAINT [CK_Dictionaries_ColorRgb]
		CHECK ([ColorRgb] IS NULL OR [ColorRgb] BETWEEN 0 AND 16777215)');

COMMIT TRANSACTION;
