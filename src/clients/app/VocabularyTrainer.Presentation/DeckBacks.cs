using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.Client.Core.Services;
using VocabularyTrainer.Presentation.Settings;

namespace VocabularyTrainer.Presentation;

/// <summary>The back each deck wears. The server keeps it; what was chosen on this computer counts until it does.</summary>
public sealed class DeckBacks(UiSettings settings, DeckCatalog decks, IDictionariesClient client)
{
	public CardBack Of(int? deck) => decks.Find(deck)?.CardBack is { } stored
		// A design this build does not know is shown as the default one.
		? Enum.IsDefined((CardBack)stored) ? (CardBack)stored : CardBack.Classic
		: settings.DeckBack(deck);

	/// <summary>Takes the choice at once, so that it can be shown before the server has answered.</summary>
	public void Show(DictionaryDto deck, CardBack back)
	{
		settings.SetDeckBack(deck.Id, back);
		decks.Replace(deck with { CardBack = (int)back });
	}

	public async Task SaveAsync(DictionaryDto deck, CardBack back)
	{
		var result = await client.UpdateAsync(new UpdateDictionaryRequest(deck.Id, deck.Name, deck.LanguageCode, deck.AlgorithmCode, CardBack: (int)back));
		if (!result.Successful)
			throw new InvalidOperationException(Messages.Of(result));
	}

	public void Forget(int deck) => settings.SetDeckBack(deck, CardBack.Classic);
}
