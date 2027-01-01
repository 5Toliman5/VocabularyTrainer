using System.Globalization;
using VocabularyTrainer.Client.Core.Models;

namespace VocabularyTrainer.WinForms.Features.Decks
{
	public interface IDecksView
	{
		event EventHandler? AddDeckClickRequested;
		event EventHandler? UpdateDeckRequested;
		event EventHandler? DeleteDeckRequested;
		event EventHandler? MyDecksPageEntered;

		IWin32Window DialogOwner { get; }
		IReadOnlyList<CultureInfo> NeutralCultures { get; }

		int? SelectedDeckId { get; }
		string InputDeckName { get; }
		string InputLanguageCode { get; }
		string SelectedDeckAlgorithmCode { get; }
		int SelectedDeckColorRgb { get; }
		int? SelectedNewWordsPerDay { get; }

		void EnsureDeckSelected();
		void LoadAlgorithms(IReadOnlyList<AlgorithmInfo> algorithms);
		void CloseDeckSettings();
		void SelectDeck(int id);
	}
}
