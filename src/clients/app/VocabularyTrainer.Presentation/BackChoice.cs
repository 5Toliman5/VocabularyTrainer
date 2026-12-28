using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.Client.Core.Services;
using VocabularyTrainer.Presentation.Settings;

namespace VocabularyTrainer.Presentation;

/// <summary>A back chosen for a deck beside the faces, apart from the deck's other settings.</summary>
public sealed class BackChoice(DeckBacks backs, DeckCatalog decks, ShellViewModel shell, ActionRunner runner, IWordsClient words)
{
	public CardBack Of(int deck) => backs.Of(deck);

	/// <summary>The newest word of the deck, to show its cards with; null when there is none to show.</summary>
	public async Task<WordDto?> SampleAsync(int deckId)
	{
		WordDto? sample = null;
		await runner.ReportAsync(async () =>
		{
			try
			{
				sample = (await words.GetPagedAsync(new GetWordsPagedRequest { DictionaryId = deckId, PageSize = 1 })).Items.FirstOrDefault();
			}
			catch (Exception ex) when (ServerFailures.IsTemporary(ex))
			{
				// The made-up word stands in: a picture of a card is not worth an error message.
			}
		});
		return sample;
	}

	public Task ChooseAsync(int deckId, CardBack back)
	{
		if (decks.Find(deckId) is not { } deck || backs.Of(deckId) == back)
			return Task.CompletedTask;

		backs.Show(deck, back);
		shell.CardsRestyled();
		return runner.ReportAsync(() => backs.SaveAsync(deck, back));
	}
}
