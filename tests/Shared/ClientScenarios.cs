using Common;
using Common.Wrappers;
using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.Client.Core.Services;

namespace VocabularyTrainer.SharedScenarios;

public sealed record Clients(IDecksClient Decks, IWordsClient Words, ITrainingClient Training, IAlgorithmCatalog Algorithms, IRemindersClient Reminders);

// What the screens may expect of the client interfaces, run against the local database
// and against ApiClient with the real API: the two modes must not differ.
public abstract class ClientScenarios
{
	// Clients of a user who has nothing yet.
	protected abstract Task<Clients> NewUserAsync();

	[Fact]
	public async Task DeckTranslationLanguageIsPreservedForOldUpdatesAndCanBeCleared()
	{
		var clients = await NewUserAsync();
		Failed(await clients.Decks.AddAsync(new AddDeckRequest("Invalid", "de", TranslationLanguageCode: "12345678901")), ResultErrorKind.Validation, ErrorCodes.Deck.InvalidDetails);
		var deck = Success(await clients.Decks.AddAsync(new AddDeckRequest("Languages", "de", TranslationLanguageCode: "ru")));
		Assert.Equal("ru", deck.TranslationLanguageCode);
		Failed(await clients.Decks.UpdateAsync(new UpdateDeckRequest(deck.Id, deck.Name, deck.LanguageCode, deck.AlgorithmCode, TranslationLanguageCode: "12345678901")), ResultErrorKind.Validation, ErrorCodes.Deck.InvalidDetails);

		Success(await clients.Decks.UpdateAsync(new UpdateDeckRequest(deck.Id, deck.Name, deck.LanguageCode, deck.AlgorithmCode)));
		Assert.Equal("ru", (await clients.Decks.GetByIdAsync(deck.Id))!.TranslationLanguageCode);

		Success(await clients.Decks.UpdateAsync(new UpdateDeckRequest(deck.Id, deck.Name, deck.LanguageCode, deck.AlgorithmCode, TranslationLanguageCode: "en")));
		Assert.Equal("en", (await clients.Decks.GetByIdAsync(deck.Id))!.TranslationLanguageCode);

		Success(await clients.Decks.UpdateAsync(new UpdateDeckRequest(deck.Id, deck.Name, deck.LanguageCode, deck.AlgorithmCode, TranslationLanguageCode: "")));
		Assert.Null((await clients.Decks.GetByIdAsync(deck.Id))!.TranslationLanguageCode);
	}

	[Fact]
	public async Task Decks_AreKeptWithTheSameRules()
	{
		var clients = await NewUserAsync();
		Assert.Empty(await clients.Decks.GetAllAsync());

		var english = Success(await clients.Decks.AddAsync(new AddDeckRequest(" Français ", "fr", AlgorithmCodes.Fsrs, 0x112233, 5, 2)));
		Assert.Equal(("Français", "fr", 5, 2, true), (english.Name, english.LanguageCode, english.NewWordsPerDay, english.CardBack, english.HasSchedule));
		Assert.Equal(english, await clients.Decks.GetByIdAsync(english.Id));
		Assert.Null(await clients.Decks.GetByIdAsync(english.Id + 1000));

		Failed(await clients.Decks.AddAsync(new AddDeckRequest("FRANÇAIS", null)), ResultErrorKind.Conflict, ErrorCodes.Deck.AlreadyExists);
		Failed(await clients.Decks.AddAsync(new AddDeckRequest("Other", null, "Nothing")), ResultErrorKind.Validation, ErrorCodes.Deck.UnknownAlgorithm);
		Failed(await clients.Decks.UpdateAsync(new UpdateDeckRequest(english.Id + 1000, "Other", null, AlgorithmCodes.Fsrs)), ResultErrorKind.NotFound, ErrorCodes.Deck.NotFound);

		var second = Success(await clients.Decks.AddAsync(new AddDeckRequest("Second", null)));
		Assert.False(second.HasSchedule);
		Success(await clients.Decks.UpdateAsync(new UpdateDeckRequest(second.Id, "Renamed", "de", second.AlgorithmCode)));
		Assert.Contains(await clients.Decks.GetAllAsync(), d => d.Name == "Renamed" && d.LanguageCode == "de");
		Success(await clients.Decks.DeleteAsync(second.Id));
		Assert.Single(await clients.Decks.GetAllAsync());
		Success(await clients.Decks.DeleteAsync(english.Id));
		Assert.Empty(await clients.Decks.GetAllAsync());
	}

	[Fact]
	public async Task Words_AreAddedChangedAndRemoved()
	{
		var clients = await NewUserAsync();
		var deck = await NewDeckAsync(clients, AlgorithmCodes.WeightBased);

		var id = Success(await clients.Words.AddAsync(Word(deck, " Haus ", "дом")));
		Failed(await clients.Words.AddAsync(Word(deck, "haus", "здание")), ResultErrorKind.Conflict, ErrorCodes.Word.AlreadyExists);
		Failed(await clients.Words.AddAsync(Word(deck, "  ", "пусто")), ResultErrorKind.Validation, ErrorCodes.Word.InvalidValue);
		Failed(await clients.Words.AddAsync(Word(deck + 1000, "Baum", "дерево")), ResultErrorKind.NotFound, ErrorCodes.Deck.NotFound);

		var emptyId = Success(await clients.Words.AddAsync(new AddWordRequest("empty", [], deck)));
		var empty = (await clients.Words.GetByIdAsync(emptyId))!;
		Assert.Empty(empty.Translations);
		Success(await clients.Words.UpdateAsync(new UpdateWordRequest(emptyId, "empty", [new("hint", TranslationKind.Explanation)], empty.DateModified)));
		Assert.Equal(TranslationKind.Explanation, Assert.Single((await clients.Words.GetByIdAsync(emptyId))!.Translations).Kind);
		Success(await clients.Words.DeleteAsync(emptyId));

		var word = (await clients.Words.GetByIdAsync(id))!;
		Assert.Equal(("Haus", "дом", "Words"), (word.Value, word.PrimaryTranslation, word.DeckName));
		Assert.Equal(DateTimeKind.Utc, word.DateModified.Kind);
		Assert.Equal(DateTimeKind.Local, word.DateAdded.Kind);
		Assert.InRange(word.DateAdded, DateTime.Now.AddMinutes(-5), DateTime.Now.AddMinutes(5));

		IReadOnlyList<WordTranslationDto> entries = [new("здание"), new("ein Haus", TranslationKind.Mnemonic)];
		var change = new UpdateWordRequest(id, "Gebäude", entries, word.DateModified);
		Success(await clients.Words.UpdateAsync(change));
		Failed(await clients.Words.UpdateAsync(change), ResultErrorKind.Conflict, ErrorCodes.Word.Stale);

		var changed = Assert.Single(await clients.Words.GetAllAsync(deck));
		Assert.Equal(entries, changed.Translations);

		Success(await clients.Words.DeleteAsync(id));
		Failed(await clients.Words.DeleteAsync(id), ResultErrorKind.NotFound, ErrorCodes.Word.NotFound);
		Assert.Null(await clients.Words.GetByIdAsync(id));
	}

	[Fact]
	public async Task Pages_SearchSortAndFilterWithoutRegardToCase()
	{
		var clients = await NewUserAsync();
		var deck = await NewDeckAsync(clients, AlgorithmCodes.WeightBased);
		Success(await clients.Words.AddAsync(Word(deck, "Zug", "поезд")));
		Success(await clients.Words.AddAsync(Word(deck, "Apfel", "Яблоко")));
		Success(await clients.Words.AddAsync(Word(deck, "Ärger", "яблоки")));

		var sorted = await clients.Words.GetPagedAsync(new GetWordsPagedRequest { PageSize = 2, SortBy = WordSortBy.Value, SortDesc = false });
		Assert.Equal((3, 1, 2, true), (sorted.TotalCount, sorted.Page, sorted.TotalPages, sorted.HasNextPage));
		Assert.Equal(["Apfel", "Ärger"], sorted.Items.Select(w => w.Value));
		Assert.Equal("Яблоко", Assert.Single(sorted.Items[0].Translations).Text);
		Assert.Null(sorted.Items[0].SupportedGrades);

		var found = await clients.Words.GetPagedAsync(new GetWordsPagedRequest
		{
			DeckId = deck, Search = "ЯБЛОК", Language = "de",
			DateFrom = DateTime.Now.AddDays(-1), DateTo = DateTime.Now.AddDays(1),
		});
		Assert.Equal(2, found.TotalCount);

		var later = await clients.Words.GetPagedAsync(new GetWordsPagedRequest { DateFrom = DateTime.Now.AddDays(1) });
		Assert.Equal(0, later.TotalCount);
	}

	[Theory]
	[InlineData(AlgorithmCodes.WeightBased)]
	[InlineData(AlgorithmCodes.Fsrs)]
	[InlineData(AlgorithmCodes.Leitner)]
	public async Task Training_CountsAReviewOnceAndTakesItBack(string algorithm)
	{
		var clients = await NewUserAsync();
		var deck = await NewDeckAsync(clients, algorithm);
		var wordId = Success(await clients.Words.AddAsync(Word(deck, "Baum", "дерево")));
		var scope = DeckScope.Single(deck);
		var info = (await clients.Algorithms.GetAllAsync()).Single(a => a.Code == algorithm);

		var card = Assert.Single(await clients.Training.GetCandidatesAsync(scope, 10));
		Assert.Equal((wordId, algorithm), (card.Id, card.AlgorithmCode));
		Assert.Equal(info.SupportedGrades, card.SupportedGrades);
		Assert.NotNull(card.RepeatGrades);
		Assert.Equal(info.SupportedGrades, await clients.Training.GetSupportedGradesAsync(deck));
		var before = await clients.Training.GetStatusAsync(scope);

		var review = new ReviewWordRequest(wordId, deck, ReviewGrade.Good, Guid.NewGuid());
		Success(await clients.Training.ApplyReviewAsync(review));
		Success(await clients.Training.ApplyReviewAsync(review));
		var after = await clients.Training.GetStatusAsync(scope);
		Assert.Equal(1, after.ReviewedToday);
		Assert.Equal(info.HasSchedule, after.NextDueAt > DateTime.UtcNow);

		Success(await clients.Training.UndoReviewAsync(review.ReviewId));
		Assert.Equal(before, await clients.Training.GetStatusAsync(scope));

		Failed(await clients.Training.UndoReviewAsync(Guid.NewGuid()), ResultErrorKind.NotFound, ErrorCodes.Training.ReviewNotFound);
		Failed(await clients.Training.ApplyReviewAsync(review with { ReviewId = Guid.Empty }), ResultErrorKind.Validation, ErrorCodes.Training.InvalidReviewId);
		Failed(await clients.Training.ApplyReviewAsync(review with { WordId = wordId + 1000, ReviewId = Guid.NewGuid() }), ResultErrorKind.NotFound, ErrorCodes.Word.NotFound);
	}

	[Fact]
	public async Task Reminders_AreKeptAndCountOnlyScheduledDecks()
	{
		var clients = await NewUserAsync();

		var initial = await clients.Reminders.GetSettingsAsync();
		Assert.Equal((false, new TimeOnly(19, 0), 7), (initial.Enabled, initial.Time, initial.Days.Count));

		Success(await clients.Reminders.SaveSettingsAsync(new ReminderSettings(true, new TimeOnly(8, 30), [DayOfWeek.Friday, DayOfWeek.Monday])));
		Success(await clients.Reminders.SaveSettingsAsync(new ReminderSettings(true, new TimeOnly(21, 15), [DayOfWeek.Saturday, DayOfWeek.Sunday])));
		var saved = await clients.Reminders.GetSettingsAsync();
		Assert.Equal((true, new TimeOnly(21, 15)), (saved.Enabled, saved.Time));
		Assert.Equal([DayOfWeek.Sunday, DayOfWeek.Saturday], saved.Days);
		Failed(await clients.Reminders.SaveSettingsAsync(saved with { Days = [] }), ResultErrorKind.Validation, ErrorCodes.Reminders.InvalidSettings);

		// One answered card in every kind of deck: tomorrow only the scheduled ones wait.
		foreach (var algorithm in new[] { AlgorithmCodes.Fsrs, AlgorithmCodes.Leitner, AlgorithmCodes.WeightBased })
		{
			var deck = Success(await clients.Decks.AddAsync(new AddDeckRequest(algorithm, "de", algorithm))).Id;
			var word = Success(await clients.Words.AddAsync(Word(deck, "Baum", "дерево")));
			Success(await clients.Words.AddAsync(Word(deck, "Haus", "дом")));
			Success(await clients.Training.ApplyReviewAsync(new ReviewWordRequest(word, deck, ReviewGrade.Good, Guid.NewGuid())));
		}

		var forecast = await clients.Reminders.GetForecastAsync([DateTime.UtcNow, DateTime.UtcNow.AddDays(400)]);
		Assert.Equal([0, 2], forecast.Select(item => item.Due));
	}

	[Fact]
	public async Task Algorithms_AreDescribedAlike()
	{
		var algorithms = await (await NewUserAsync()).Algorithms.GetAllAsync();

		Assert.Equal([AlgorithmCodes.Fsrs, AlgorithmCodes.Leitner, AlgorithmCodes.WeightBased], algorithms.Select(a => a.Code).Order(StringComparer.Ordinal));
		Assert.All(algorithms, a => Assert.NotEmpty(a.SupportedGrades));
	}

	private static async Task<int> NewDeckAsync(Clients clients, string algorithm) =>
		Success(await clients.Decks.AddAsync(new AddDeckRequest("Words", "de", algorithm))).Id;

	private static AddWordRequest Word(int deckId, string value, string translation) =>
		new(value, [new WordTranslationDto(translation)], deckId);

	private static void Success(Result result) => Assert.True(result.Successful, result.ErrorMessage);

	private static T Success<T>(Result<T> result)
	{
		Assert.True(result.Successful, result.ErrorMessage);

		return result.Value;
	}

	private static void Failed(IResult result, ResultErrorKind kind, string code)
	{
		Assert.False(result.Successful);
		Assert.Equal((kind, code), (result.ErrorKind, result.ErrorCode));
		Assert.NotEmpty(result.ErrorMessage);
	}
}
