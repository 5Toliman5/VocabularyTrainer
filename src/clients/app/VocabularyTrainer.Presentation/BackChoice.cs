using VocabularyTrainer.Presentation.Settings;

namespace VocabularyTrainer.Presentation;

/// <summary>A back chosen for a deck beside the faces, apart from the deck's other settings.</summary>
public sealed class BackChoice(DeckBacks backs, DeckCatalog decks, ShellViewModel shell, ActionRunner runner)
{
	public CardBack Of(int deck) => backs.Of(deck);

	public Task ChooseAsync(int deckId, CardBack back)
	{
		if (decks.Find(deckId) is not { } deck || backs.Of(deckId) == back)
			return Task.CompletedTask;

		backs.Show(deck, back);
		shell.CardsRestyled();
		return runner.ReportAsync(() => backs.SaveAsync(deck, back));
	}
}
