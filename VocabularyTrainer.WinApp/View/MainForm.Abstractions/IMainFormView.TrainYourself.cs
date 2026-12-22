using VocabularyTrainer.Client.Core.Models;

namespace VocabularyTrainer.WinApp.View
{
	public partial interface IMainFormView
	{
		event EventHandler TrainingPageEntered;
		event EventHandler<ReviewGrade>? GradeRequested;
		event EventHandler<int?> TrainingDictionaryChanged;
		event EventHandler? DeleteWordRequested;
		event EventHandler? ShowNextWordRequested;
		event EventHandler? ShowTranslationRequested;

		int? SelectedTrainingDictionaryId { get; }

		void SetGrades(IReadOnlyList<ReviewGrade> grades);
		void ClearShowWordOutput();
		void DisplayNewWord(string word);
		void DisplayTranslation(string translation);
		void SetCurrentWordDictionary(string dictName);
		void SetShowNextButtonText(string text);
	}
}
