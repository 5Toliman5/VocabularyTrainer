using VocabularyTrainer.Domain.Models;
using VocabularyTrainer.Domain.Repositories;
using VocabularyTrainer.IntegrationTests.Support;

namespace VocabularyTrainer.IntegrationTests.DataAccessTests
{
	// The same names, searches and order as in LocalTests/TextRulesTests: the local database must follow them.
	public class TextRulesTests(DatabaseFixture database) : IClassFixture<DatabaseFixture>
	{
		[Fact]
		public async Task DictionaryNames_KeepAccentsApartAndSortByAlphabet()
		{
			var user = await database.CreateUserAsync();

			foreach (var name in new[] { "яблоко", "zebra", "Арбуз", "éclair", "Eclair", "ёлка", "Apfel" })
			{
				await database.CreateDictionaryAsync(user, name);
			}

			var dictionaries = await database.Run<IDictionaryRepository, List<DictionaryDto>>(repository => repository.GetAllAsync(user));

			Assert.Equal(["Apfel", "Eclair", "éclair", "zebra", "Арбуз", "ёлка", "яблоко"], dictionaries.Select(d => d.Name));
		}

		[Theory]
		[InlineData("ДОМ", 1)]
		[InlineData("HOUSE", 1)]
		[InlineData("über", 1)]
		[InlineData("uber", 0)]
		[InlineData("100%", 0)]
		public async Task Search_IgnoresCaseInWordsAndTranslations(string search, int found)
		{
			var user = await database.CreateUserAsync();
			var dictionary = await database.CreateDictionaryAsync(user);
			await database.CreateWordAsync(user, dictionary, "дом", "House");
			await database.CreateWordAsync(user, dictionary, "Über", "над");

			var page = await database.Run<IWordRepository, PagedResult<WordDto>>(repository =>
				repository.GetPagedAsync(new GetWordsPagedRequest { UserId = user, Search = search }));

			Assert.Equal(found, page.TotalCount);
		}

		[Theory]
		[InlineData(WordSortBy.Value)]
		[InlineData(WordSortBy.Translation)]
		public async Task Words_SortByAlphabet(WordSortBy sort)
		{
			var user = await database.CreateUserAsync();
			var dictionary = await database.CreateDictionaryAsync(user);

			foreach (var word in new[] { "яма", "Арка", "ёж", "ель" })
			{
				await database.CreateWordAsync(user, dictionary, word, word);
			}

			var page = await database.Run<IWordRepository, PagedResult<WordDto>>(repository =>
				repository.GetPagedAsync(new GetWordsPagedRequest { UserId = user, SortBy = sort, SortDesc = false }));

			Assert.Equal(["Арка", "ёж", "ель", "яма"], page.Items.Select(word => word.Value));
		}
	}
}
