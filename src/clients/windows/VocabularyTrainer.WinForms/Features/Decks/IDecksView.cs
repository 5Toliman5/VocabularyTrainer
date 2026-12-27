using System.Globalization;
using VocabularyTrainer.Client.Core.Models;

namespace VocabularyTrainer.WinForms.Features.Decks
{
	public interface IDecksView
	{
		event EventHandler? AddDictionaryClickRequested;
		event EventHandler? UpdateDictionaryRequested;
		event EventHandler? DeleteDictionaryRequested;
		event EventHandler? MyDictionariesPageEntered;

		IWin32Window DialogOwner { get; }
		IReadOnlyList<CultureInfo> NeutralCultures { get; }

		int? SelectedDeckId { get; }
		string InputDictionaryName { get; }
		string InputLanguageCode { get; }
		string SelectedDictionaryAlgorithmCode { get; }
		int SelectedDictionaryColorRgb { get; }
		int? SelectedNewWordsPerDay { get; }

		void EnsureDeckSelected();
		void LoadAlgorithms(IReadOnlyList<AlgorithmInfo> algorithms);
		void CloseDeckSettings();
		void SelectDeck(int id);
	}
}
