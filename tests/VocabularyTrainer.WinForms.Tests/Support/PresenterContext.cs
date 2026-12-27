using System.Net.Http;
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
			Decks = new DeckCatalog(Dictionaries, Shell);
			HasDecks(new DictionaryDto(1, "English", "en", AlgorithmCodes.WeightBased, 2));
		}

		public IShellView Shell { get; } = Substitute.For<IShellView>();
		public IDictionariesClient Dictionaries { get; } = Substitute.For<IDictionariesClient>();
		public ViewActionRunner Runner { get; }
		public DeckCatalog Decks { get; }

		public void HasDecks(params DictionaryDto[] decks) => Dictionaries.GetAllAsync().Returns(decks.ToList());

		public static HttpRequestException Unreachable() => new("offline");
	}
}
