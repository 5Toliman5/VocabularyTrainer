using Microsoft.Extensions.Logging.Abstractions;
using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.Client.Core.Services;
using VocabularyTrainer.WinForms.Features.Shell;

namespace VocabularyTrainer.WinForms.Tests.Support
{
	// Presenter handlers are async void, but with already completed tasks they finish before the event raise returns.
	internal sealed class PresenterContext
	{
		public PresenterContext()
		{
			Runner = new ViewActionRunner(Shell, NullLogger<ViewActionRunner>.Instance);
			Decks = new DeckCatalog(DecksClient, Shell);
			HasDecks(new DeckDto(1, "English", "en", AlgorithmCodes.WeightBased, 2));
		}

		public IShellView Shell { get; } = Substitute.For<IShellView>();
		public IDecksClient DecksClient { get; } = Substitute.For<IDecksClient>();
		public ViewActionRunner Runner { get; }
		public DeckCatalog Decks { get; }

		public void HasDecks(params DeckDto[] decks) => DecksClient.GetAllAsync().Returns(decks.ToList());

		public static LocalDataException Busy() => new(LocalDataError.Busy);
	}
}
