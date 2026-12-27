using System.Globalization;
using VocabularyTrainer.Client.Core.Models;

namespace VocabularyTrainer.WinForms.Features.Decks.NewDeck
{
	public interface IAddDictionaryFormView
	{
		event EventHandler? ConfirmRequested;

		string DictionaryName { get; }
		string DictionaryLanguageCode { get; }
		string DictionaryAlgorithmCode { get; }

		void Initialize(IReadOnlyList<CultureInfo> neutralCultures, IReadOnlyList<AlgorithmInfo> algorithms);
		void ShowValidationError(string message);
		void CompleteSuccessfully();
	}
}
