using System.Globalization;
using VocabularyTrainer.Client.Core.Models;

namespace VocabularyTrainer.WinForms.Features.Decks.NewDeck
{
	public interface IAddDeckPrompt
	{
		DeckInputEventArgs? ShowModal(IWin32Window owner, IReadOnlyList<CultureInfo> cultures, IReadOnlyList<AlgorithmInfo> algorithms);
	}
}
