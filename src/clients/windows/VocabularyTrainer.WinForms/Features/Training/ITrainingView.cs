using VocabularyTrainer.Client.Core.Models;

namespace VocabularyTrainer.WinForms.Features.Training
{
	public interface ITrainingView
	{
		event EventHandler? TrainingPageEntered;
		event EventHandler<ReviewGrade>? GradeRequested;
		event EventHandler? DiscardRequested;
		event EventHandler? EarlyPracticeRequested;
		event EventHandler<int?>? TrainingDeckChanged;
		event EventHandler? DeleteWordRequested;
		event EventHandler? ShowNextWordRequested;
		event EventHandler? ShowTranslationRequested;
		event EventHandler? UndoRequested;

		int? SelectedTrainingDeckId { get; }

		void SetGrades(IReadOnlyList<ReviewGrade> grades);
		void SetTrainingAlgorithm(string? algorithmCode);
		void SetEarlyPracticeAvailable(bool available);
		void SetNextTrainingDue(DateTime? dueAt);
		void SetTrainingQueueEmpty(bool empty);
		void SetTrainingDeckRemaining(int remaining);
		void ResetTrainingTable();
		Task AnimateDiscardedWordAsync();
		Task AnimateDiscardToDeckAsync();
		Task AnimateDeletedWordAsync();
		Task ReturnCardToDeckAsync();
		bool ConfirmTrainingWordDeletion(string word);
		void ClearShowWordOutput();
		void DisplayNewWord(string word);
		void DisplayTranslation(string translation);
		void DisplayTrainingMessage(string message);
		void SetCurrentWordDeck(string deckName);
		void SetShowNextButtonText(string text);
		void SetUndoAvailable(bool available);
		void SetTodayStatus(TrainingStatus status, bool hasSchedule);

		// Puts the last answered card back, taking it off the discard pile.
		void TakeBackCard(bool wasDiscarded);
	}
}
