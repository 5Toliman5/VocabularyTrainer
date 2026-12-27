using VocabularyTrainer.Client.Core.Models;

namespace VocabularyTrainer.WinForms.Features.Decks
{
	public interface IAddCardView
	{
		event EventHandler? AddWordRequested;

		string InputWord { get; }
		IReadOnlyList<WordTranslationDto> InputTranslations { get; }
		int? SelectedDeckId { get; }

		bool ValidateAddWordInput();
		Task ClearAddWordInputAsync();
		void ShowAddingDictionaryError(string message);
	}
}
