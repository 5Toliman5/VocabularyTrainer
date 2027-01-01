CREATE TABLE [dbo].[Words]
(
	[ID]             INT NOT NULL PRIMARY KEY IDENTITY,
	[UserId]         [int] NOT NULL FOREIGN KEY REFERENCES Users(ID),
	[DeckId]   [int] NOT NULL CONSTRAINT [FK_Words_Decks] FOREIGN KEY REFERENCES Decks(ID) ON DELETE CASCADE,
	[Value]          [nvarchar](200) NOT NULL,
	[NormalizedText] [nvarchar](200) NOT NULL,
	[LanguageCode]   [nvarchar](10) NOT NULL,
	[DateAdded]      [datetime2] NOT NULL CONSTRAINT [DF_Words_DateAdded]    DEFAULT GETUTCDATE(),
	[DateModified]   [datetime2] NOT NULL CONSTRAINT [DF_Words_DateModified] DEFAULT GETUTCDATE(),
	CONSTRAINT [UQ_Words_User_Dict_Normalized] UNIQUE ([UserId], [DeckId], [NormalizedText])
)
GO

CREATE INDEX IX_Words_UserId           ON [dbo].[Words] ([UserId]);
GO

CREATE INDEX IX_Words_DeckId     ON [dbo].[Words] ([DeckId]);
GO

CREATE INDEX IX_Words_DateAdded        ON [dbo].[Words] ([DateAdded]);
GO

CREATE INDEX IX_Words_NormalizedText   ON [dbo].[Words] ([NormalizedText]);
