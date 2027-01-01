CREATE TABLE [dbo].[WordWeightBasedParams]
(
	[WordId] [int] NOT NULL FOREIGN KEY REFERENCES Words(ID) ON DELETE CASCADE,
	[TargetKind] [int] NOT NULL CONSTRAINT [DF_WordWeightBasedParams_TargetKind] DEFAULT 0,
	[Weight] [int] NOT NULL CONSTRAINT [DF_WordWeightBasedParams_Weight] DEFAULT 0,
	CONSTRAINT [PK_WordWeightBasedParams] PRIMARY KEY ([WordId], [TargetKind])
)
