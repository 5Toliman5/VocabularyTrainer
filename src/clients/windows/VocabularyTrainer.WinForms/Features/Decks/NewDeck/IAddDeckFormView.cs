using System.Globalization;
using VocabularyTrainer.Client.Core.Models;

namespace VocabularyTrainer.WinForms.Features.Decks.NewDeck
{
	public interface IAddDeckFormView
	{
		event EventHandler? ConfirmRequested;

		string DeckName { get; }
		string DeckLanguageCode { get; }
		string DeckAlgorithmCode { get; }

		void Initialize(IReadOnlyList<CultureInfo> neutralCultures, IReadOnlyList<AlgorithmInfo> algorithms);
		void ShowValidationError(string message);
		void CompleteSuccessfully();
	}
}
