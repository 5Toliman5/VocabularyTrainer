using CommunityToolkit.Mvvm.ComponentModel;
using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.Client.Core.Services;

namespace VocabularyTrainer.Presentation;

/// <summary>The deck list the screens share.</summary>
public sealed partial class DeckCatalog(IDictionariesClient client) : ObservableObject
{
	[ObservableProperty]
	private IReadOnlyList<DictionaryDto> _decks = [];

	public DictionaryDto? Find(int? id) => Decks.FirstOrDefault(deck => deck.Id == id);

	public async Task RefreshAsync() => Decks = await client.GetAllAsync();

	public void Replace(DictionaryDto changed) => Decks = [.. Decks.Select(deck => deck.Id == changed.Id ? changed : deck)];
}
