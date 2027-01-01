using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.Client.Core.Services;

namespace VocabularyTrainer.WinForms.Features.Shell
{
	// The deck list the pages share; every change is pushed to the window.
	public class DeckCatalog(IDecksClient decksClient, IShellView shell)
	{
		private List<DeckDto> _decks = [];

		public IReadOnlyList<DeckDto> Decks => _decks;

		public DeckDto? Find(int id) => _decks.FirstOrDefault(deck => deck.Id == id);

		public async Task RefreshAsync()
		{
			_decks = await decksClient.GetAllAsync();
			shell.LoadDecks(_decks);
		}

		public void CountAddedWord(int deckId)
		{
			var index = _decks.FindIndex(deck => deck.Id == deckId);
			if (index < 0) return;

			_decks[index] = _decks[index] with { WordCount = _decks[index].WordCount + 1 };
			shell.LoadDecks(_decks);
		}
	}
}
