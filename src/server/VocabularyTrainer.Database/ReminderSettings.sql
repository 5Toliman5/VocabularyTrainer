CREATE TABLE [dbo].[ReminderSettings]
(
	[UserId]  [int] NOT NULL CONSTRAINT [PK_ReminderSettings] PRIMARY KEY
		CONSTRAINT [FK_ReminderSettings_Users] REFERENCES Users(ID) ON DELETE CASCADE,
	[Enabled] [bit] NOT NULL,
	[Minutes] [int] NOT NULL CONSTRAINT [CK_ReminderSettings_Minutes] CHECK ([Minutes] BETWEEN 0 AND 1439),
	[Days]    [int] NOT NULL CONSTRAINT [CK_ReminderSettings_Days] CHECK ([Days] BETWEEN 0 AND 127)
)
