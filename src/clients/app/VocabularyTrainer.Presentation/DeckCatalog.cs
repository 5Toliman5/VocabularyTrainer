using CommunityToolkit.Mvvm.ComponentModel;
using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.Client.Core.Services;

namespace VocabularyTrainer.Presentation;

/// <summary>The deck list the screens share.</summary>
public sealed partial class DeckCatalog(IDecksClient client) : ObservableObject
{
	[ObservableProperty]
	private IReadOnlyList<DeckDto> _decks = [];

	public DeckDto? Find(int? id) => Decks.FirstOrDefault(deck => deck.Id == id);

	public async Task RefreshAsync() => Decks = await client.GetAllAsync();

	public void Replace(DeckDto changed) => Decks = [.. Decks.Select(deck => deck.Id == changed.Id ? changed : deck)];
}
