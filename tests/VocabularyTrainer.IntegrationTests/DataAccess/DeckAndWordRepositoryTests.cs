using VocabularyTrainer.Domain.Exceptions;
using VocabularyTrainer.Domain.Models;
using VocabularyTrainer.Domain.Repositories;
using VocabularyTrainer.IntegrationTests.Support;

namespace VocabularyTrainer.IntegrationTests.DataAccessTests
{
	public class DeckAndWordRepositoryTests(DatabaseFixture db) : IClassFixture<DatabaseFixture>
	{
		[Fact]
		public async Task Algorithms_EnsureExistsIsIdempotent()
		{
			var before = await db.AlgorithmIdAsync(AlgorithmCodes.Fsrs);

			await db.Run<IAlgorithmRepository>(algorithms => algorithms.EnsureExistsAsync(AlgorithmCodes.Fsrs));

			Assert.Equal(before, await db.AlgorithmIdAsync(AlgorithmCodes.Fsrs));
			Assert.Null(await db.Run<IAlgorithmRepository, int?>(algorithms => algorithms.GetIdByCodeAsync("Nope")));
		}

		[Fact]
		public async Task Decks_AreListedByNameWithWordCounts()
		{
			var userId = await db.CreateUserAsync();
			var second = await db.CreateDeckAsync(userId, "Beta", algorithm: AlgorithmCodes.Fsrs);
			await db.CreateDeckAsync(userId, "Alpha");
			await db.CreateWordAsync(userId, second, "one");

			var all = await AllAsync(userId);

			Assert.Equal(["Alpha", "Beta"], all.Select(d => d.Name));
			Assert.Equal(1, all[1].WordCount);
			Assert.Equal(AlgorithmCodes.Fsrs, all[1].AlgorithmCode);
		}

		[Fact]
		public async Task Decks_AreInvisibleToOtherUsers()
		{
			var owner = await db.CreateUserAsync();
			var stranger = await db.CreateUserAsync();
			var id = await db.CreateDeckAsync(owner);
			await db.CreateDeckAsync(owner);

			Assert.Null(await GetAsync(id, stranger));
			Assert.False(await DeleteAsync(id, stranger));
			Assert.NotNull(await GetAsync(id, owner));
		}

		[Fact]
		public async Task DeckName_IsUniquePerUser()
		{
			var userId = await db.CreateUserAsync();
			await db.CreateDeckAsync(userId, "Same");
			var other = await db.CreateDeckAsync(userId, "Other");
			var algorithmId = await db.AlgorithmIdAsync(AlgorithmCodes.WeightBased);
			var rename = new UpdateDeckRequest(other, userId, "Same", "en", AlgorithmCodes.WeightBased);

			await Assert.ThrowsAsync<DuplicateKeyException>(() => db.CreateDeckAsync(userId, "Same"));
			await Assert.ThrowsAsync<DuplicateKeyException>(() =>
				db.Run<IDeckRepository, int>(decks => decks.UpdateAsync(rename, algorithmId)));

			await db.CreateDeckAsync(await db.CreateUserAsync(), "Same");
		}

		[Fact]
		public async Task Update_ChangesTheWordsLanguageAndKeepsTheColorWhenNoneIsSent()
		{
			var userId = await db.CreateUserAsync();
			var id = await db.CreateDeckAsync(userId, language: "en");
			var wordId = await db.CreateWordAsync(userId, id, "word");
			var algorithmId = await db.AlgorithmIdAsync(AlgorithmCodes.Fsrs);

			await UpdateAsync(new UpdateDeckRequest(id, userId, "Renamed", "de", AlgorithmCodes.Fsrs, 0x123456), algorithmId);
			await UpdateAsync(new UpdateDeckRequest(id, userId, "Renamed", "de", AlgorithmCodes.Fsrs), algorithmId);

			var deck = await GetAsync(id, userId);
			Assert.Equal("Renamed", deck.Name);
			Assert.Equal(AlgorithmCodes.Fsrs, deck.AlgorithmCode);
			Assert.Equal(0x123456, deck.ColorRgb);
			Assert.Equal("de", (await WordAsync(wordId, userId)).LanguageCode);
		}

		[Fact]
		public async Task CardBack_IsKeptAndSurvivesAnUpdateWithoutOne()
		{
			var userId = await db.CreateUserAsync();
			var id = await db.CreateDeckAsync(userId);
			var algorithmId = await db.AlgorithmIdAsync(AlgorithmCodes.WeightBased);
			Assert.Null((await GetAsync(id, userId)).CardBack);

			await UpdateAsync(new UpdateDeckRequest(id, userId, "Deck", "en", AlgorithmCodes.WeightBased, CardBack: 3), algorithmId);
			await UpdateAsync(new UpdateDeckRequest(id, userId, "Deck", "en", AlgorithmCodes.WeightBased), algorithmId);

			Assert.Equal(3, (await GetAsync(id, userId)).CardBack);
		}

		[Fact]
		public async Task Update_OfAForeignDeck_ChangesNothing()
		{
			var owner = await db.CreateUserAsync();
			var id = await db.CreateDeckAsync(owner, "Mine");
			var algorithmId = await db.AlgorithmIdAsync(AlgorithmCodes.WeightBased);
			var request = new UpdateDeckRequest(id, await db.CreateUserAsync(), "Taken", null, AlgorithmCodes.WeightBased);

			Assert.Equal(0, await UpdateAsync(request, algorithmId));
			Assert.Equal("Mine", (await GetAsync(id, owner)).Name);
		}

		[Fact]
		public async Task Delete_RemovesTheDeckWithItsWords()
		{
			var userId = await db.CreateUserAsync();
			var doomed = await db.CreateDeckAsync(userId);
			await db.CreateDeckAsync(userId);
			var wordId = await db.CreateWordAsync(userId, doomed, "word");

			Assert.True(await DeleteAsync(doomed, userId));
			Assert.Null(await WordAsync(wordId, userId));
		}

		[Fact]
		public async Task Delete_OfTheLastDeck_Succeeds()
		{
			var userId = await db.CreateUserAsync();
			var only = await db.CreateDeckAsync(userId);

			Assert.True(await DeleteAsync(only, userId));
			Assert.Null(await GetAsync(only, userId));
		}

		[Fact]
		public async Task Delete_RunConcurrently_DeletesBothDecks()
		{
			var userId = await db.CreateUserAsync();
			var first = await db.CreateDeckAsync(userId);
			var second = await db.CreateDeckAsync(userId);

			await Task.WhenAll(DeleteAsync(first, userId), DeleteAsync(second, userId));

			Assert.Empty(await AllAsync(userId));
		}

		[Fact]
		public async Task AddWord_StoresTranslationsInOrderAndTakesTheDeckLanguage()
		{
			var userId = await db.CreateUserAsync();
			var deckId = await db.CreateDeckAsync(userId, "Spanish", "es");
			var request = new AddWordRequest("Casa",
				[new("house"), new("a building", TranslationKind.Explanation), new("home", TranslationKind.Mnemonic)],
				userId, deckId);

			var id = await db.Run<IWordRepository, int>(words => words.AddAsync(request, "casa"));
			var word = await WordAsync(id, userId);

			Assert.Equal("es", word.LanguageCode);
			Assert.Equal("Spanish", word.DeckName);
			Assert.Equal(request.Translations, word.Translations);
			Assert.NotEqual(default, word.DateAdded);
		}

		[Fact]
		public async Task AddWord_RejectsDuplicatesAndForeignDecks()
		{
			var userId = await db.CreateUserAsync();
			var deckId = await db.CreateDeckAsync(userId);
			await db.CreateWordAsync(userId, deckId, "word");
			var stranger = await db.CreateUserAsync();

			await Assert.ThrowsAsync<DuplicateKeyException>(() => db.CreateWordAsync(userId, deckId, "WORD"));
			await Assert.ThrowsAsync<EntityNotFoundException>(() => db.CreateWordAsync(stranger, deckId, "word"));
		}

		[Fact]
		public async Task UpdateWord_ReplacesTheContentAndAdvancesTheVersion()
		{
			var userId = await db.CreateUserAsync();
			var id = await db.CreateWordAsync(userId, await db.CreateDeckAsync(userId), "old");
			var original = await WordAsync(id, userId);
			var request = new UpdateWordRequest(id, userId, "new", [new("first"), new("second")], original.DateModified);

			Assert.True(await UpdateWordAsync(request, "new"));

			var updated = await WordAsync(id, userId);
			Assert.Equal("new", updated.Value);
			Assert.Equal(["first", "second"], updated.Translations.Select(t => t.Text));
			Assert.True(updated.DateModified > original.DateModified);
			await Assert.ThrowsAsync<StaleWordException>(() => UpdateWordAsync(request, "newer"));
		}

		[Fact]
		public async Task UpdateWord_ToAnExistingText_ThrowsDuplicateKey()
		{
			var userId = await db.CreateUserAsync();
			var deckId = await db.CreateDeckAsync(userId);
			await db.CreateWordAsync(userId, deckId, "taken");
			var id = await db.CreateWordAsync(userId, deckId, "free");
			var version = (await WordAsync(id, userId)).DateModified;

			await Assert.ThrowsAsync<DuplicateKeyException>(() =>
				UpdateWordAsync(new UpdateWordRequest(id, userId, "taken", [new("x")], version), "taken"));
		}

		[Fact]
		public async Task WordsOfAnotherUser_CannotBeReadChangedOrDeleted()
		{
			var owner = await db.CreateUserAsync();
			var stranger = await db.CreateUserAsync();
			var id = await db.CreateWordAsync(owner, await db.CreateDeckAsync(owner), "secret");
			var version = (await WordAsync(id, owner)).DateModified;

			Assert.Null(await WordAsync(id, stranger));
			Assert.False(await UpdateWordAsync(new UpdateWordRequest(id, stranger, "x", [new("y")], version), "x"));
			Assert.Equal(0, await db.Run<IWordRepository, int>(words => words.DeleteAsync(id, stranger)));
			Assert.Empty(await db.Run<IWordRepository, List<WordDto>>(words => words.GetByIdsAsync(stranger, [id])));
			Assert.Equal(1, await db.Run<IWordRepository, int>(words => words.DeleteAsync(id, owner)));
		}

		[Fact]
		public async Task GetAll_AndGetByIds_FilterByDeckAndIds()
		{
			var userId = await db.CreateUserAsync();
			var first = await db.CreateDeckAsync(userId);
			var second = await db.CreateDeckAsync(userId);
			var a = await db.CreateWordAsync(userId, first, "a");
			var b = await db.CreateWordAsync(userId, second, "b");

			var all = await db.Run<IWordRepository, List<WordDto>>(words => words.GetAllAsync(userId));
			var scoped = await db.Run<IWordRepository, List<WordDto>>(words => words.GetAllAsync(userId, second));
			var byIds = await db.Run<IWordRepository, List<WordDto>>(words => words.GetByIdsAsync(userId, [a]));
			var none = await db.Run<IWordRepository, List<WordDto>>(words => words.GetByIdsAsync(userId, []));

			Assert.Equal(2, all.Count);
			Assert.Equal(b, Assert.Single(scoped).Id);
			Assert.Equal(a, Assert.Single(byIds).Id);
			Assert.Empty(none);
		}

		[Theory]
		[InlineData(WordSortBy.Value, false, "apple,banana,cherry")]
		[InlineData(WordSortBy.Value, true, "cherry,banana,apple")]
		[InlineData(WordSortBy.Translation, false, "cherry,banana,apple")]
		[InlineData(WordSortBy.Translation, true, "apple,banana,cherry")]
		[InlineData(WordSortBy.DateAdded, false, "banana,apple,cherry")]
		[InlineData(WordSortBy.DateAdded, true, "cherry,apple,banana")]
		public async Task Paged_Sorts(WordSortBy sortBy, bool descending, string expected)
		{
			var userId = await SeedFruitAsync();

			var page = await PagedAsync(new GetWordsPagedRequest { UserId = userId, SortBy = sortBy, SortDesc = descending });

			Assert.Equal(expected.Split(','), page.Items.Select(w => w.Value));
		}

		[Theory]
		[InlineData(WordSortBy.DeckName)]
		[InlineData(WordSortBy.Language)]
		public async Task Paged_SortsByDeckAndLanguage(WordSortBy sortBy)
		{
			var userId = await db.CreateUserAsync();
			await db.CreateWordAsync(userId, await db.CreateDeckAsync(userId, "B", "fr"), "second");
			await db.CreateWordAsync(userId, await db.CreateDeckAsync(userId, "A", "de"), "first");

			var ascending = await PagedAsync(new GetWordsPagedRequest { UserId = userId, SortBy = sortBy, SortDesc = false });
			var descending = await PagedAsync(new GetWordsPagedRequest { UserId = userId, SortBy = sortBy, SortDesc = true });

			Assert.Equal(["first", "second"], ascending.Items.Select(w => w.Value));
			Assert.Equal(["second", "first"], descending.Items.Select(w => w.Value));
		}

		[Fact]
		public async Task Paged_SlicesAndCounts()
		{
			var userId = await SeedFruitAsync();

			var page = await PagedAsync(new GetWordsPagedRequest
			{
				UserId = userId, Page = 2, PageSize = 2, SortBy = WordSortBy.Value, SortDesc = false,
			});

			Assert.Equal(3, page.TotalCount);
			Assert.Equal("cherry", Assert.Single(page.Items).Value);
		}

		[Theory]
		[InlineData("  ban ", "banana")]
		[InlineData("zzz", "apple")]
		public async Task Paged_SearchesValuesAndTranslations(string search, string expected)
		{
			var userId = await SeedFruitAsync();

			var page = await PagedAsync(new GetWordsPagedRequest { UserId = userId, Search = search });

			Assert.Equal(expected, Assert.Single(page.Items).Value);
		}

		[Fact]
		public async Task Paged_FiltersByLanguageAndDate()
		{
			var userId = await SeedFruitAsync();
			var all = await PagedAsync(new GetWordsPagedRequest { UserId = userId, SortBy = WordSortBy.DateAdded, SortDesc = false });
			var middle = all.Items[1].DateAdded;

			var from = await PagedAsync(new GetWordsPagedRequest { UserId = userId, DateFrom = middle });
			var to = await PagedAsync(new GetWordsPagedRequest { UserId = userId, DateTo = middle });
			var english = await PagedAsync(new GetWordsPagedRequest { UserId = userId, Language = "en" });
			var german = await PagedAsync(new GetWordsPagedRequest { UserId = userId, Language = "de" });

			Assert.Equal(2, from.TotalCount);
			Assert.Equal(2, to.TotalCount);
			Assert.Equal(3, english.TotalCount);
			Assert.Equal(0, german.TotalCount);
		}

		// Added in the order banana, apple, cherry, with distinct timestamps.
		private async Task<int> SeedFruitAsync()
		{
			var userId = await db.CreateUserAsync();
			var deckId = await db.CreateDeckAsync(userId);

			foreach (var (value, translation) in new[] { ("banana", "yellow"), ("apple", "zzz"), ("cherry", "red") })
			{
				await db.CreateWordAsync(userId, deckId, value, translation);
				await Task.Delay(20);
			}

			return userId;
		}

		private Task<List<DeckDto>> AllAsync(int userId) =>
			db.Run<IDeckRepository, List<DeckDto>>(decks => decks.GetAllAsync(userId));

		private Task<DeckDto> GetAsync(int id, int userId) =>
			db.Run<IDeckRepository, DeckDto>(decks => decks.GetByIdAsync(id, userId));

		private Task<int> UpdateAsync(UpdateDeckRequest request, int algorithmId) =>
			db.Run<IDeckRepository, int>(decks => decks.UpdateAsync(request, algorithmId));

		private Task<bool> DeleteAsync(int id, int userId) =>
			db.Run<IDeckRepository, bool>(decks => decks.DeleteAsync(id, userId));

		private Task<WordDto> WordAsync(int id, int userId) =>
			db.Run<IWordRepository, WordDto>(words => words.GetByIdAsync(id, userId));

		private Task<bool> UpdateWordAsync(UpdateWordRequest request, string normalized) =>
			db.Run<IWordRepository, bool>(words => words.UpdateAsync(request, normalized));

		private Task<PagedResult<WordDto>> PagedAsync(GetWordsPagedRequest request) =>
			db.Run<IWordRepository, PagedResult<WordDto>>(words => words.GetPagedAsync(request));
	}
}
