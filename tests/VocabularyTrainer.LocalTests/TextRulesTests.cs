using Common;
using VocabularyTrainer.Application.Abstractions;
using VocabularyTrainer.Domain.Models;

namespace VocabularyTrainer.LocalTests;

// SQLite on its own ignores case only for Latin letters; these rules are those of the server database.
public class TextRulesTests
{
	[Theory]
	[InlineData("Verbs", "VERBS")]
	[InlineData("Глаголы", "глаголы")]
	[InlineData("Übung", "übung")]
	public async Task DictionaryNames_AreUniqueIgnoringCase(string first, string second)
	{
		await using var database = await LocalDatabase.CreateAsync();
		await database.NewDictionaryAsync(first);

		var repeated = await database.AddDictionaryAsync(second);

		Assert.Equal(ErrorCodes.Dictionary.AlreadyExists, repeated.ErrorCode);
	}

	[Fact]
	public async Task DictionaryNames_KeepAccentsApartAndSortByAlphabet()
	{
		await using var database = await LocalDatabase.CreateAsync();

		foreach (var name in new[] { "яблоко", "zebra", "Арбуз", "éclair", "Eclair", "ёлка", "Apfel" })
		{
			Assert.True((await database.AddDictionaryAsync(name)).Successful, name);
		}

		var names = await database.Run<IApiDictionaryService, List<string>>(async service =>
			(await service.GetAllAsync(database.UserId)).Select(dictionary => dictionary.Name).ToList());

		Assert.Equal(["Apfel", "Eclair", "éclair", "zebra", "Арбуз", "ёлка", "яблоко"], names);
	}

	[Fact]
	public async Task Words_AreUniqueIgnoringCase()
	{
		await using var database = await LocalDatabase.CreateAsync();
		var dictionary = await database.NewDictionaryAsync();
		Assert.True((await database.AddWordAsync(dictionary, "Дом")).Successful);

		var repeated = await database.AddWordAsync(dictionary, "дом");

		Assert.Equal(ErrorCodes.Word.AlreadyExists, repeated.ErrorCode);
	}

	[Theory]
	[InlineData("ДОМ", 1)]
	[InlineData("HOUSE", 1)]
	[InlineData("über", 1)]
	[InlineData("uber", 0)]
	[InlineData("100%", 0)]
	public async Task Search_IgnoresCaseInWordsAndTranslations(string search, int found)
	{
		await using var database = await LocalDatabase.CreateAsync();
		var dictionary = await database.NewDictionaryAsync();
		await database.AddWordAsync(dictionary, "дом", "House");
		await database.AddWordAsync(dictionary, "Über", "над");

		var page = await database.Run<IApiWordService, PagedResult<WordDto>>(service =>
			service.GetPagedAsync(new GetWordsPagedRequest { UserId = database.UserId, Search = search }));

		Assert.Equal(found, page.TotalCount);
	}

	[Theory]
	[InlineData(WordSortBy.Value)]
	[InlineData(WordSortBy.Translation)]
	public async Task Words_SortByAlphabet(WordSortBy sort)
	{
		await using var database = await LocalDatabase.CreateAsync();
		var dictionary = await database.NewDictionaryAsync();

		foreach (var word in new[] { "яма", "Арка", "ёж", "ель" })
		{
			await database.AddWordAsync(dictionary, word, word);
		}

		var page = await database.Run<IApiWordService, PagedResult<WordDto>>(service =>
			service.GetPagedAsync(new GetWordsPagedRequest { UserId = database.UserId, SortBy = sort, SortDesc = false }));

		Assert.Equal(["Арка", "ёж", "ель", "яма"], page.Items.Select(word => word.Value));
	}
}
