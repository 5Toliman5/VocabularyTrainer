using System.Globalization;
using VocabularyTrainer.Client.Core.Models;

namespace VocabularyTrainer.WinApp.View
{
	public partial interface IMainFormView
	{
		event EventHandler? AddDictionaryClickRequested;
		event EventHandler? UpdateDictionaryRequested;
		event EventHandler? DeleteDictionaryRequested;
		event EventHandler? MyDictionariesPageEntered;

		IWin32Window DialogOwner { get; }
		IReadOnlyList<CultureInfo> NeutralCultures { get; }

		int? SelectedMyWordsDictionaryId { get; }
		string InputDictionaryName { get; }
		string InputLanguageCode { get; }
		string SelectedDictionaryAlgorithmCode { get; }
		int SelectedDictionaryColorRgb { get; }

		void ClearMyWordsDictionaryInput();
		void LoadAlgorithms(IReadOnlyList<AlgorithmInfo> algorithms);
		void CloseDeckSettings();
		void SelectDeck(int id);
	}
}
