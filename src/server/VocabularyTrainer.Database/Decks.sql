CREATE TABLE [dbo].[Decks]
(
	[ID]           INT NOT NULL PRIMARY KEY IDENTITY,
	[UserId]       [int] NOT NULL FOREIGN KEY REFERENCES Users(ID),
	[Name]         [nvarchar](50) NOT NULL,
	[LanguageCode] [nvarchar](10) NULL,
	[TranslationLanguageCode] [nvarchar](10) NULL,
	[AlgorithmId]  [int] NOT NULL FOREIGN KEY REFERENCES Algorithms(ID),
	[ColorRgb]     [int] NULL,
	[NewWordsPerDay] [int] NOT NULL CONSTRAINT [DF_Decks_NewWordsPerDay] DEFAULT 20,
	[CardBack]     [int] NULL,
	CONSTRAINT [CK_Decks_CardBack] CHECK ([CardBack] IS NULL OR [CardBack] >= 0),
	CONSTRAINT [CK_Decks_NewWordsPerDay] CHECK ([NewWordsPerDay] BETWEEN 0 AND 1000),
	CONSTRAINT [CK_Decks_ColorRgb] CHECK ([ColorRgb] IS NULL OR [ColorRgb] BETWEEN 0 AND 16777215),
	CONSTRAINT [UQ_Decks_UserId_Name] UNIQUE ([UserId], [Name])
)
GO

CREATE INDEX IX_Decks_AlgorithmId ON [dbo].[Decks] ([AlgorithmId]);
