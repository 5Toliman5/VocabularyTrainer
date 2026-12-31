CREATE TABLE [dbo].[Dictionaries]
(
	[ID]           INT NOT NULL PRIMARY KEY IDENTITY,
	[UserId]       [int] NOT NULL FOREIGN KEY REFERENCES Users(ID),
	[Name]         [nvarchar](50) NOT NULL,
	[LanguageCode] [nvarchar](10) NULL,
	[TranslationLanguageCode] [nvarchar](10) NULL,
	[AlgorithmId]  [int] NOT NULL FOREIGN KEY REFERENCES Algorithms(ID),
	[ColorRgb]     [int] NULL,
	[NewWordsPerDay] [int] NOT NULL CONSTRAINT [DF_Dictionaries_NewWordsPerDay] DEFAULT 20,
	[CardBack]     [int] NULL,
	CONSTRAINT [CK_Dictionaries_CardBack] CHECK ([CardBack] IS NULL OR [CardBack] >= 0),
	CONSTRAINT [CK_Dictionaries_NewWordsPerDay] CHECK ([NewWordsPerDay] BETWEEN 0 AND 1000),
	CONSTRAINT [CK_Dictionaries_ColorRgb] CHECK ([ColorRgb] IS NULL OR [ColorRgb] BETWEEN 0 AND 16777215),
	CONSTRAINT [UQ_Dictionaries_UserId_Name] UNIQUE ([UserId], [Name])
)
GO

CREATE INDEX IX_Dictionaries_AlgorithmId ON [dbo].[Dictionaries] ([AlgorithmId]);
