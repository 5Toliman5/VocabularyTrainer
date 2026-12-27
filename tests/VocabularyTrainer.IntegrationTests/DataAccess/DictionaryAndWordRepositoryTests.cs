using VocabularyTrainer.Domain.Exceptions;
using VocabularyTrainer.Domain.Models;
using VocabularyTrainer.Domain.Repositories;
using VocabularyTrainer.IntegrationTests.Support;

namespace VocabularyTrainer.IntegrationTests.DataAccessTests
{
	public class DictionaryAndWordRepositoryTests(DatabaseFixture db) : IClassFixture<DatabaseFixture>
	{
		[Fact]
		public async Task Algorithms_EnsureExistsIsIdempotent()
		{
			var before = await db.AlgorithmIdAsync(AlgorithmCodes.Sm2);

			await db.Run<IAlgorithmRepository>(algorithms => algorithms.EnsureExistsAsync(AlgorithmCodes.Sm2));

			Assert.Equal(before, await db.AlgorithmIdAsync(AlgorithmCodes.Sm2));
			Assert.Null(await db.Run<IAlgorithmRepository, int?>(algorithms => algorithms.GetIdByCodeAsync("Nope")));
		}

		[Fact]
		public async Task Dictionaries_AreListedByNameWithWordCounts()
		{
			var userId = await db.CreateUserAsync();
			var second = await db.CreateDictionaryAsync(userId, "Beta", algorithm: AlgorithmCodes.Sm2);
			await db.CreateDictionaryAsync(userId, "Alpha");
			await db.CreateWordAsync(userId, second, "one");

			var all = await AllAsync(userId);

			Assert.Equal(["Alpha", "Beta"], all.Select(d => d.Name));
			Assert.Equal(1, all[1].WordCount);
			Assert.Equal(AlgorithmCodes.Sm2, all[1].AlgorithmCode);
		}

		[Fact]
		public async Task Dictionaries_AreInvisibleToOtherUsers()
		{
			var owner = await db.CreateUserAsync();
			var stranger = await db.CreateUserAsync();
			var id = await db.CreateDictionaryAsync(owner);
			await db.CreateDictionaryAsync(owner);

			Assert.Null(await GetAsync(id, stranger));
			Assert.False(await DeleteAsync(id, stranger));
			Assert.NotNull(await GetAsync(id, owner));
		}

		[Fact]
		public async Task DictionaryName_IsUniquePerUser()
		{
			var userId = await db.CreateUserAsync();
			await db.CreateDictionaryAsync(userId, "Same");
			var other = await db.CreateDictionaryAsync(userId, "Other");
			var algorithmId = await db.AlgorithmIdAsync(AlgorithmCodes.WeightBased);
			var rename = new UpdateDictionaryRequest(other, userId, "Same", "en", AlgorithmCodes.WeightBased);

			await Assert.ThrowsAsync<DuplicateKeyException>(() => db.CreateDictionaryAsync(userId, "Same"));
			await Assert.ThrowsAsync<DuplicateKeyException>(() =>
				db.Run<IDictionaryRepository, int>(dictionaries => dictionaries.UpdateAsync(rename, algorithmId)));

			await db.CreateDictionaryAsync(await db.CreateUserAsync(), "Same");
		}

		[Fact]
		public async Task Update_ChangesTheWordsLanguageAndKeepsTheColorWhenNoneIsSent()
		{
			var userId = await db.CreateUserAsync();
			var id = await db.CreateDictionaryAsync(userId, language: "en");
			var wordId = await db.CreateWordAsync(userId, id, "word");
			var algorithmId = await db.AlgorithmIdAsync(AlgorithmCodes.Sm2);

			await UpdateAsync(new UpdateDictionaryRequest(id, userId, "Renamed", "de", AlgorithmCodes.Sm2, 0x123456), algorithmId);
			await UpdateAsync(new UpdateDictionaryRequest(id, userId, "Renamed", "de", AlgorithmCodes.Sm2), algorithmId);

			var dictionary = await GetAsync(id, userId);
			Assert.Equal("Renamed", dictionary.Name);
			Assert.Equal(AlgorithmCodes.Sm2, dictionary.AlgorithmCode);
			Assert.Equal(0x123456, dictionary.ColorRgb);
			Assert.Equal("de", (await WordAsync(wordId, userId)).LanguageCode);
		}

		[Fact]
		public async Task CardBack_IsKeptAndSurvivesAnUpdateWithoutOne()
		{
			var userId = await db.CreateUserAsync();
			var id = await db.CreateDictionaryAsync(userId);
			var algorithmId = await db.AlgorithmIdAsync(AlgorithmCodes.WeightBased);
			Assert.Null((await GetAsync(id, userId)).CardBack);

			await UpdateAsync(new UpdateDictionaryRequest(id, userId, "Deck", "en", AlgorithmCodes.WeightBased, CardBack: 3), algorithmId);
			await UpdateAsync(new UpdateDictionaryRequest(id, userId, "Deck", "en", AlgorithmCodes.WeightBased), algorithmId);

			Assert.Equal(3, (await GetAsync(id, userId)).CardBack);
		}

		[Fact]
		public async Task Update_OfAForeignDictionary_ChangesNothing()
		{
			var owner = await db.CreateUserAsync();
			var id = await db.CreateDictionaryAsync(owner, "Mine");
			var algorithmId = await db.AlgorithmIdAsync(AlgorithmCodes.WeightBased);
			var request = new UpdateDictionaryRequest(id, await db.CreateUserAsync(), "Taken", null, AlgorithmCodes.WeightBased);

			Assert.Equal(0, await UpdateAsync(request, algorithmId));
			Assert.Equal("Mine", (await GetAsync(id, owner)).Name);
		}

		[Fact]
		public async Task Delete_RemovesTheDictionaryWithItsWords()
		{
			var userId = await db.CreateUserAsync();
			var doomed = await db.CreateDictionaryAsync(userId);
			await db.CreateDictionaryAsync(userId);
			var wordId = await db.CreateWordAsync(userId, doomed, "word");

			Assert.True(await DeleteAsync(doomed, userId));
			Assert.Null(await WordAsync(wordId, userId));
		}

		[Fact]
		public async Task Delete_OfTheLastDictionary_IsRefused()
		{
			var userId = await db.CreateUserAsync();
			var only = await db.CreateDictionaryAsync(userId);

			await Assert.ThrowsAsync<DomainValidationException>(() => DeleteAsync(only, userId));
			Assert.NotNull(await GetAsync(only, userId));
		}

		[Fact]
		public async Task Delete_RunConcurrently_LeavesOneDictionary()
		{
			var userId = await db.CreateUserAsync();
			var first = await db.CreateDictionaryAsync(userId);
			var second = await db.CreateDictionaryAsync(userId);

			await Assert.ThrowsAsync<DomainValidationException>(() =>
				Task.WhenAll(DeleteAsync(first, userId), DeleteAsync(second, userId)));

			Assert.Single(await AllAsync(userId));
		}

		[Fact]
		public async Task AddWord_StoresTranslationsInOrderAndTakesTheDictionaryLanguage()
		{
			var userId = await db.CreateUserAsync();
			var dictionaryId = await db.CreateDictionaryAsync(userId, "Spanish", "es");
			var request = new AddWordRequest("Casa",
				[new("house"), new("a building", TranslationKind.Explanation), new("home", TranslationKind.Mnemonic)],
				userId, dictionaryId);

			var id = await db.Run<IWordRepository, int>(words => words.AddAsync(request, "casa"));
			var word = await WordAsync(id, userId);

			Assert.Equal("es", word.LanguageCode);
			Assert.Equal("Spanish", word.DictionaryName);
			Assert.Equal(request.Translations, word.Translations);
			Assert.NotEqual(default, word.DateAdded);
		}

		[Fact]
		public async Task AddWord_RejectsDuplicatesAndForeignDictionaries()
		{
			var userId = await db.CreateUserAsync();
			var dictionaryId = await db.CreateDictionaryAsync(userId);
			await db.CreateWordAsync(userId, dictionaryId, "word");
			var stranger = await db.CreateUserAsync();

			await Assert.ThrowsAsync<DuplicateKeyException>(() => db.CreateWordAsync(userId, dictionaryId, "WORD"));
			await Assert.ThrowsAsync<EntityNotFoundException>(() => db.CreateWordAsync(stranger, dictionaryId, "word"));
		}

		[Fact]
		public async Task UpdateWord_ReplacesTheContentAndAdvancesTheVersion()
		{
			var userId = await db.CreateUserAsync();
			var id = await db.CreateWordAsync(userId, await db.CreateDictionaryAsync(userId), "old");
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
			var dictionaryId = await db.CreateDictionaryAsync(userId);
			await db.CreateWordAsync(userId, dictionaryId, "taken");
			var id = await db.CreateWordAsync(userId, dictionaryId, "free");
			var version = (await WordAsync(id, userId)).DateModified;

			await Assert.ThrowsAsync<DuplicateKeyException>(() =>
				UpdateWordAsync(new UpdateWordRequest(id, userId, "taken", [new("x")], version), "taken"));
		}

		[Fact]
		public async Task WordsOfAnotherUser_CannotBeReadChangedOrDeleted()
		{
			var owner = await db.CreateUserAsync();
			var stranger = await db.CreateUserAsync();
			var id = await db.CreateWordAsync(owner, await db.CreateDictionaryAsync(owner), "secret");
			var version = (await WordAsync(id, owner)).DateModified;

			Assert.Null(await WordAsync(id, stranger));
			Assert.False(await UpdateWordAsync(new UpdateWordRequest(id, stranger, "x", [new("y")], version), "x"));
			Assert.Equal(0, await db.Run<IWordRepository, int>(words => words.DeleteAsync(id, stranger)));
			Assert.Empty(await db.Run<IWordRepository, List<WordDto>>(words => words.GetByIdsAsync(stranger, [id])));
			Assert.Equal(1, await db.Run<IWordRepository, int>(words => words.DeleteAsync(id, owner)));
		}

		[Fact]
		public async Task GetAll_AndGetByIds_FilterByDictionaryAndIds()
		{
			var userId = await db.CreateUserAsync();
			var first = await db.CreateDictionaryAsync(userId);
			var second = await db.CreateDictionaryAsync(userId);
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
		[InlineData(WordSortBy.DictionaryName)]
		[InlineData(WordSortBy.Language)]
		public async Task Paged_SortsByDictionaryAndLanguage(WordSortBy sortBy)
		{
			var userId = await db.CreateUserAsync();
			await db.CreateWordAsync(userId, await db.CreateDictionaryAsync(userId, "B", "fr"), "second");
			await db.CreateWordAsync(userId, await db.CreateDictionaryAsync(userId, "A", "de"), "first");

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
			var dictionaryId = await db.CreateDictionaryAsync(userId);

			foreach (var (value, translation) in new[] { ("banana", "yellow"), ("apple", "zzz"), ("cherry", "red") })
			{
				await db.CreateWordAsync(userId, dictionaryId, value, translation);
				await Task.Delay(20);
			}

			return userId;
		}

		private Task<List<DictionaryDto>> AllAsync(int userId) =>
			db.Run<IDictionaryRepository, List<DictionaryDto>>(dictionaries => dictionaries.GetAllAsync(userId));

		private Task<DictionaryDto> GetAsync(int id, int userId) =>
			db.Run<IDictionaryRepository, DictionaryDto>(dictionaries => dictionaries.GetByIdAsync(id, userId));

		private Task<int> UpdateAsync(UpdateDictionaryRequest request, int algorithmId) =>
			db.Run<IDictionaryRepository, int>(dictionaries => dictionaries.UpdateAsync(request, algorithmId));

		private Task<bool> DeleteAsync(int id, int userId) =>
			db.Run<IDictionaryRepository, bool>(dictionaries => dictionaries.DeleteAsync(id, userId));

		private Task<WordDto> WordAsync(int id, int userId) =>
			db.Run<IWordRepository, WordDto>(words => words.GetByIdAsync(id, userId));

		private Task<bool> UpdateWordAsync(UpdateWordRequest request, string normalized) =>
			db.Run<IWordRepository, bool>(words => words.UpdateAsync(request, normalized));

		private Task<PagedResult<WordDto>> PagedAsync(GetWordsPagedRequest request) =>
			db.Run<IWordRepository, PagedResult<WordDto>>(words => words.GetPagedAsync(request));
	}
}
