SET XACT_ABORT ON;
IF COL_LENGTH('dbo.Dictionaries', 'TranslationLanguageCode') IS NULL
    ALTER TABLE dbo.Dictionaries ADD TranslationLanguageCode nvarchar(10) NULL;
