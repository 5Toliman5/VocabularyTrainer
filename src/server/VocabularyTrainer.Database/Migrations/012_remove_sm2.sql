SET XACT_ABORT ON;
BEGIN TRANSACTION;

IF NOT EXISTS (SELECT 1 FROM dbo.Algorithms WHERE Code = N'Fsrs')
	INSERT INTO dbo.Algorithms (Code) VALUES (N'Fsrs');

UPDATE d SET d.AlgorithmId = (SELECT ID FROM dbo.Algorithms WHERE Code = N'Fsrs')
FROM dbo.Dictionaries d
JOIN dbo.Algorithms a ON a.ID = d.AlgorithmId
WHERE a.Code = N'Sm2';

-- FSRS wrote this for a word it took over from SM-2; undo now treats it as a word without a state.
UPDATE dbo.TrainingReviews SET PreviousState = N'none' WHERE PreviousState = N'sm2';

DELETE FROM dbo.Algorithms WHERE Code = N'Sm2';

DROP TABLE IF EXISTS dbo.WordSm2Params;

COMMIT TRANSACTION;
