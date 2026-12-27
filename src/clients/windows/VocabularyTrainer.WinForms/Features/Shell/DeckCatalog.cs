using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.Client.Core.Services;

namespace VocabularyTrainer.WinForms.Features.Shell
{
	// The deck list the pages share; every change is pushed to the window.
	public class DeckCatalog(IDictionariesClient dictionariesClient, IShellView shell)
	{
		private List<DictionaryDto> _decks = [];

		public IReadOnlyList<DictionaryDto> Decks => _decks;

		public DictionaryDto? Find(int id) => _decks.FirstOrDefault(deck => deck.Id == id);

		public async Task RefreshAsync()
		{
			_decks = await dictionariesClient.GetAllAsync();
			shell.LoadDictionaries(_decks);
		}

		public void CountAddedWord(int deckId)
		{
			var index = _decks.FindIndex(deck => deck.Id == deckId);
			if (index < 0) return;

			_decks[index] = _decks[index] with { WordCount = _decks[index].WordCount + 1 };
			shell.LoadDictionaries(_decks);
		}
	}
}
