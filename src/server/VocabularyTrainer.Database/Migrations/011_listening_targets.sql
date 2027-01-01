SET XACT_ABORT ON;
BEGIN TRANSACTION;

DECLARE @drop NVARCHAR(400);

IF COL_LENGTH(N'dbo.WordWeightBasedParams', N'TargetKind') IS NULL
BEGIN
	ALTER TABLE [dbo].[WordWeightBasedParams] ADD [TargetKind] INT NOT NULL CONSTRAINT [DF_WordWeightBasedParams_TargetKind] DEFAULT 0;

	-- The old primary key was created unnamed.
	SET @drop = (SELECT N'ALTER TABLE [dbo].[WordWeightBasedParams] DROP CONSTRAINT ' + QUOTENAME(name)
		FROM sys.key_constraints WHERE parent_object_id = OBJECT_ID(N'dbo.WordWeightBasedParams') AND type = 'PK');
	EXEC sys.sp_executesql @drop;
	EXEC sys.sp_executesql N'ALTER TABLE [dbo].[WordWeightBasedParams] ADD CONSTRAINT [PK_WordWeightBasedParams] PRIMARY KEY ([WordId], [TargetKind]);';
END

-- 012 removes this table, so a rerun may not find it.
IF OBJECT_ID(N'dbo.WordSm2Params', N'U') IS NOT NULL AND COL_LENGTH(N'dbo.WordSm2Params', N'TargetKind') IS NULL
BEGIN
	ALTER TABLE [dbo].[WordSm2Params] ADD [TargetKind] INT NOT NULL CONSTRAINT [DF_WordSm2Params_TargetKind] DEFAULT 0;

	-- The old primary key was created unnamed.
	SET @drop = (SELECT N'ALTER TABLE [dbo].[WordSm2Params] DROP CONSTRAINT ' + QUOTENAME(name)
		FROM sys.key_constraints WHERE parent_object_id = OBJECT_ID(N'dbo.WordSm2Params') AND type = 'PK');
	EXEC sys.sp_executesql @drop;
	EXEC sys.sp_executesql N'ALTER TABLE [dbo].[WordSm2Params] ADD CONSTRAINT [PK_WordSm2Params] PRIMARY KEY ([WordId], [TargetKind]);';
END

IF COL_LENGTH(N'dbo.WordFsrsParams', N'TargetKind') IS NULL
BEGIN
	ALTER TABLE [dbo].[WordFsrsParams] ADD [TargetKind] INT NOT NULL CONSTRAINT [DF_WordFsrsParams_TargetKind] DEFAULT 0;

	-- The old primary key was created unnamed.
	SET @drop = (SELECT N'ALTER TABLE [dbo].[WordFsrsParams] DROP CONSTRAINT ' + QUOTENAME(name)
		FROM sys.key_constraints WHERE parent_object_id = OBJECT_ID(N'dbo.WordFsrsParams') AND type = 'PK');
	EXEC sys.sp_executesql @drop;
	EXEC sys.sp_executesql N'ALTER TABLE [dbo].[WordFsrsParams] ADD CONSTRAINT [PK_WordFsrsParams] PRIMARY KEY ([WordId], [TargetKind]);';
END

COMMIT TRANSACTION;
