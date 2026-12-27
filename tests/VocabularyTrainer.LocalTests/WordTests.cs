using Common;
using Common.Wrappers;
using VocabularyTrainer.Application.Abstractions;
using VocabularyTrainer.Domain.Models;

namespace VocabularyTrainer.LocalTests;

public class WordTests
{
	[Fact]
	public async Task Dates_AreStoredAndReturnedAsUtc()
	{
		await using var database = await LocalDatabase.CreateAsync();
		var before = DateTime.UtcNow;

		var id = (await database.AddWordAsync(await database.NewDictionaryAsync(), "book")).Value;
		var word = await database.WordAsync(id);

		Assert.Equal(DateTimeKind.Utc, word.DateAdded.Kind);
		Assert.InRange(word.DateAdded, before, DateTime.UtcNow);

		var since = await database.Run<IApiWordService, PagedResult<WordDto>>(service =>
			service.GetPagedAsync(new GetWordsPagedRequest { UserId = database.UserId, DateFrom = before, DateTo = DateTime.UtcNow }));

		Assert.Equal(1, since.TotalCount);
	}

	[Fact]
	public async Task Update_RejectsAnEditOfAnOlderVersion()
	{
		await using var database = await LocalDatabase.CreateAsync();
		var id = (await database.AddWordAsync(await database.NewDictionaryAsync(), "book")).Value;
		var loaded = await database.WordAsync(id);

		Task<Result> Save(string value, DateTime version) => database.Run<IApiWordService, Result>(service =>
			service.UpdateAsync(new UpdateWordRequest(id, database.UserId, value, [new WordTranslationDto("книга")], version)));

		Assert.True((await Save("books", loaded.DateModified)).Successful);
		Assert.Equal(ErrorCodes.Word.Stale, (await Save("booklet", loaded.DateModified)).ErrorCode);

		var saved = await database.WordAsync(id);

		Assert.Equal("books", saved.Value);
		Assert.Equal("книга", Assert.Single(saved.Translations).Text);
		Assert.True((await Save("book", saved.DateModified)).Successful);
	}

	[Fact]
	public async Task Dictionaries_KeepTheLastOneAndDeleteWordsWithTheOthers()
	{
		await using var database = await LocalDatabase.CreateAsync();
		var kept = await database.NewDictionaryAsync("Kept");
		var removed = await database.NewDictionaryAsync("Removed");
		var word = (await database.AddWordAsync(removed, "book")).Value;

		Task<Result> Delete(int id) =>
			database.Run<IApiDictionaryService, Result>(service => service.DeleteAsync(id, database.UserId));

		Assert.True((await Delete(removed)).Successful);
		Assert.Equal(ErrorCodes.Dictionary.LastRemaining, (await Delete(kept)).ErrorCode);
		Assert.Null(await database.Run<IApiWordService, WordDto?>(service => service.GetByIdAsync(word, database.UserId)));
	}

	[Fact]
	public async Task SimultaneousWrites_AllSucceed()
	{
		await using var database = await LocalDatabase.CreateAsync();
		var dictionary = await database.NewDictionaryAsync();

		var added = await Task.WhenAll(Enumerable.Range(0, 20)
			.Select(number => Task.Run(() => database.AddWordAsync(dictionary, $"word {number}"))));

		Assert.All(added, result => Assert.True(result.Successful, result.ErrorMessage));
	}
}
