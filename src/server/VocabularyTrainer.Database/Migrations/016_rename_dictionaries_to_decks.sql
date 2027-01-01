/* "Dictionary" becomes "deck": the table, the columns that point at it and every constraint and
   index named after it. Renames only, so no row is touched. Safe to run again. */
SET XACT_ABORT ON;
BEGIN TRANSACTION;

IF OBJECT_ID(N'dbo.Dictionaries', N'U') IS NOT NULL
	EXEC sp_rename N'dbo.Dictionaries', N'Decks';

IF COL_LENGTH(N'dbo.Words', N'DictionaryId') IS NOT NULL
	EXEC sp_rename N'dbo.Words.DictionaryId', N'DeckId', N'COLUMN';

IF COL_LENGTH(N'dbo.TrainingReviews', N'DictionaryId') IS NOT NULL
	EXEC sp_rename N'dbo.TrainingReviews.DictionaryId', N'DeckId', N'COLUMN';

/* Names SQL Server made up carry the table name cut to nine characters, so they are matched too. */
DECLARE @rename nvarchar(max) = N'';

SELECT @rename += N'EXEC sp_rename N''' + source.path + N''', N'''
	+ REPLACE(REPLACE(REPLACE(REPLACE(source.name, N'Dictionaries', N'Decks'), N'Dictionary', N'Deck'), N'__Dictionar__', N'__Decks__'), N'__Dictiona__', N'__Decks__')
	+ N''', N''' + source.kind + N''';'
FROM (
	SELECT name, QUOTENAME(SCHEMA_NAME(schema_id)) + N'.' + QUOTENAME(name) AS path, N'OBJECT' AS kind
	FROM sys.objects
	WHERE type IN (N'PK', N'UQ', N'F', N'C', N'D')
	UNION ALL
	/* Indexes of keys are renamed with their constraint above. */
	SELECT i.name, QUOTENAME(OBJECT_SCHEMA_NAME(i.object_id)) + N'.' + QUOTENAME(OBJECT_NAME(i.object_id)) + N'.' + QUOTENAME(i.name), N'INDEX'
	FROM sys.indexes AS i
	JOIN sys.tables AS t ON t.object_id = i.object_id
	WHERE i.name IS NOT NULL AND i.is_primary_key = 0 AND i.is_unique_constraint = 0
) AS source
WHERE source.name LIKE N'%Dictiona%';

EXEC sys.sp_executesql @rename;

COMMIT TRANSACTION;
