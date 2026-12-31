SET XACT_ABORT ON;
BEGIN TRANSACTION;

IF OBJECT_ID(N'dbo.ReminderSettings', N'U') IS NULL
BEGIN
	CREATE TABLE [dbo].[ReminderSettings]
	(
		[UserId]  [int] NOT NULL CONSTRAINT [PK_ReminderSettings] PRIMARY KEY
			CONSTRAINT [FK_ReminderSettings_Users] REFERENCES dbo.Users(ID) ON DELETE CASCADE,
		[Enabled] [bit] NOT NULL,
		[Minutes] [int] NOT NULL CONSTRAINT [CK_ReminderSettings_Minutes] CHECK ([Minutes] BETWEEN 0 AND 1439),
		[Days]    [int] NOT NULL CONSTRAINT [CK_ReminderSettings_Days] CHECK ([Days] BETWEEN 0 AND 127)
	);
END

COMMIT TRANSACTION;
