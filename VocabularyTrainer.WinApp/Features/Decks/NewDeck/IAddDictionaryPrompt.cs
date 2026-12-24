using System.Globalization;
using VocabularyTrainer.Client.Core.Models;

namespace VocabularyTrainer.WinApp.Features.Decks.NewDeck
{
	public interface IAddDictionaryPrompt
	{
		DictionaryInputEventArgs? ShowModal(IWin32Window owner, IReadOnlyList<CultureInfo> cultures, IReadOnlyList<AlgorithmInfo> algorithms);
	}
}
