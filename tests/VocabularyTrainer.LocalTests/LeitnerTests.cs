using Common;
using Common.Wrappers;
using Microsoft.EntityFrameworkCore;
using VocabularyTrainer.Application.Abstractions;
using VocabularyTrainer.DataAccess;
using VocabularyTrainer.Domain.Models;

namespace VocabularyTrainer.LocalTests;

public class LeitnerTests
{
	[Fact]
	public async Task Queue_FollowsBoxesDatesAndTheDailyLimit()
	{
		await using var database = await LocalDatabase.CreateAsync();
		var dictionary = await database.NewDictionaryAsync(algorithm: AlgorithmCodes.Leitner);
		var first = (await database.AddWordAsync(dictionary, "book")).Value;
		var second = (await database.AddWordAsync(dictionary, "tree")).Value;
		await database.Run<VocabularyTrainerDbContext>(context =>
			context.Database.ExecuteSqlRawAsync("UPDATE Dictionaries SET NewWordsPerDay = 1"));

		Assert.Equal([first], await CardsAsync(database, dictionary));

		var answer = Answer(database, first, dictionary, ReviewGrade.Good);
		await SucceedAsync(database, answer);
		await SucceedAsync(database, answer);

		// The limit is used up, and the answered card is a day away.
		Assert.Empty(await CardsAsync(database, dictionary));
		Assert.Equal(1, await LevelAsync(database, first));

		// Early practice: a remembered card stays where it is.
		Assert.Equal([first, second], await CardsAsync(database, dictionary, includeEarly: true));
		await SucceedAsync(database, Answer(database, first, dictionary, ReviewGrade.Good));
		Assert.Equal(1, await LevelAsync(database, first));
		Assert.Equal(2, await database.Run<VocabularyTrainerDbContext, int>(context => context.TrainingReviews.CountAsync()));

		// Once due, it comes ahead of new cards and moves up.
		await MakeDueAsync(database);
		Assert.Equal(first, (await CardsAsync(database, dictionary))[0]);
		var promotion = Answer(database, first, dictionary, ReviewGrade.Good);
		await SucceedAsync(database, promotion);
		Assert.Equal(2, await LevelAsync(database, first));

		await SucceedAsync(database, Answer(database, first, dictionary, ReviewGrade.Again));
		Assert.Equal(1, await LevelAsync(database, first));

		var refused = await ReviewAsync(database, Answer(database, first, dictionary, ReviewGrade.Easy));
		Assert.Equal(ErrorCodes.Training.InvalidGrade, refused.ErrorCode);
		var stale = await database.Run<IApiTrainingService, Result>(service =>
			service.UndoReviewAsync(database.UserId, promotion.ReviewId!.Value));
		Assert.Equal(ErrorCodes.Training.UndoUnavailable, stale.ErrorCode);
	}

	[Fact]
	public async Task Undo_PutsBackTheBox_AndDeletingTheWordDropsIt()
	{
		await using var database = await LocalDatabase.CreateAsync();
		var dictionary = await database.NewDictionaryAsync(algorithm: AlgorithmCodes.Leitner);
		var word = (await database.AddWordAsync(dictionary, "book")).Value;
		await SucceedAsync(database, Answer(database, word, dictionary, ReviewGrade.Good));
		await MakeDueAsync(database);
		var second = Answer(database, word, dictionary, ReviewGrade.Good);
		await SucceedAsync(database, second);

		var undone = await database.Run<IApiTrainingService, Result>(service =>
			service.UndoReviewAsync(database.UserId, second.ReviewId!.Value));

		Assert.True(undone.Successful, undone.ErrorMessage);
		Assert.Equal(1, await LevelAsync(database, word));
		Assert.Equal([word], await CardsAsync(database, dictionary));

		await database.Run<VocabularyTrainerDbContext>(context => context.Words.Where(w => w.Id == word).ExecuteDeleteAsync());
		Assert.Null(await LevelAsync(database, word));
	}

	[Fact]
	public async Task State_IsSeparatePerTarget_AndSurvivesAnotherAlgorithm()
	{
		await using var database = await LocalDatabase.CreateAsync();
		var dictionary = await database.NewDictionaryAsync(algorithm: AlgorithmCodes.Leitner);
		var word = (await database.AddWordAsync(dictionary, "book")).Value;
		await SucceedAsync(database, Answer(database, word, dictionary, ReviewGrade.Good));

		Assert.Equal([word], await CardsAsync(database, dictionary, target: TargetKind.Listening));

		await SwitchAsync(database, dictionary, AlgorithmCodes.Fsrs);
		Assert.Equal([word], await CardsAsync(database, dictionary));
		await SwitchAsync(database, dictionary, AlgorithmCodes.Leitner);

		Assert.Empty(await CardsAsync(database, dictionary));
		Assert.Equal(1, await LevelAsync(database, word));
	}

	[Fact]
	public async Task DailyLimit_IsCountedPerTarget_AndTheStatusAgreesWithTheQueue()
	{
		await using var database = await LocalDatabase.CreateAsync();
		var dictionary = await database.NewDictionaryAsync(algorithm: AlgorithmCodes.Leitner);
		var first = (await database.AddWordAsync(dictionary, "book")).Value;
		var second = (await database.AddWordAsync(dictionary, "tree")).Value;
		await SucceedAsync(database, Answer(database, second, dictionary, ReviewGrade.Good));
		await SucceedAsync(database, Answer(database, first, dictionary, ReviewGrade.Good));
		await MakeDueAsync(database);
		await database.Run<VocabularyTrainerDbContext>(context =>
			context.Database.ExecuteSqlRawAsync("UPDATE Dictionaries SET NewWordsPerDay = 1"));

		// Recognition introduced two words today, which uses nothing of the listening limit.
		Assert.Equal([first], await CardsAsync(database, dictionary, target: TargetKind.Listening));
		var listening = await StatusAsync(database, dictionary, TargetKind.Listening);
		Assert.Equal((0, 1, null), (listening.DueCount, listening.NewCount, listening.NextDueAt));

		var reading = await StatusAsync(database, dictionary, TargetKind.Recognition);
		Assert.Equal((2, 0), (reading.DueCount, reading.NewCount));
		Assert.True(reading.NextDueAt <= DateTime.UtcNow);
	}

	[Fact]
	public async Task DeletingTheDeck_DropsTheBoxes()
	{
		await using var database = await LocalDatabase.CreateAsync();
		var dictionary = await database.NewDictionaryAsync(algorithm: AlgorithmCodes.Leitner);
		var word = (await database.AddWordAsync(dictionary, "book")).Value;
		await SucceedAsync(database, Answer(database, word, dictionary, ReviewGrade.Good));

		var deleted = await database.Run<IApiDictionaryService, Result>(service => service.DeleteAsync(dictionary, database.UserId));

		Assert.True(deleted.Successful, deleted.ErrorMessage);
		Assert.Null(await LevelAsync(database, word));
	}

	private static Task<TrainingStatus> StatusAsync(LocalDatabase database, int dictionary, TargetKind target) =>
		database.Run<IApiTrainingService, TrainingStatus>(async service =>
			(await service.GetStatusAsync(database.UserId, DictionaryScope.Single(dictionary), target: target)).Value);

	private static ReviewWordRequest Answer(LocalDatabase database, int word, int dictionary, ReviewGrade grade) =>
		new(word, database.UserId, dictionary, grade, Guid.NewGuid());

	private static Task<Result> ReviewAsync(LocalDatabase database, ReviewWordRequest request) =>
		database.Run<IApiTrainingService, Result>(service => service.ApplyReviewAsync(request));

	private static async Task SucceedAsync(LocalDatabase database, ReviewWordRequest request)
	{
		var result = await ReviewAsync(database, request);
		Assert.True(result.Successful, result.ErrorMessage);
	}

	private static Task<List<int>> CardsAsync(
		LocalDatabase database, int dictionary, bool includeEarly = false, TargetKind target = TargetKind.Recognition) =>
		database.Run<IApiTrainingService, List<int>>(async service =>
			(await service.GetCandidatesAsync(database.UserId, DictionaryScope.Single(dictionary), 10, includeEarly, target: target))
				.Value.Select(card => card.Id).ToList());

	private static Task<int?> LevelAsync(LocalDatabase database, int word) =>
		database.Run<VocabularyTrainerDbContext, int?>(context => context.WordLeitnerParams
			.Where(p => p.WordId == word && p.TargetKind == TargetKind.Recognition)
			.Select(p => (int?)p.Level)
			.SingleOrDefaultAsync());

	private static Task MakeDueAsync(LocalDatabase database)
	{
		var past = DateTime.UtcNow.AddMinutes(-1);

		return database.Run<VocabularyTrainerDbContext>(context =>
			context.WordLeitnerParams.ExecuteUpdateAsync(s => s.SetProperty(p => p.NextDueAt, past)));
	}

	private static Task SwitchAsync(LocalDatabase database, int dictionary, string algorithm) =>
		database.Run<IApiDictionaryService, Result>(service =>
			service.UpdateAsync(new UpdateDictionaryRequest(dictionary, database.UserId, "English", "en", algorithm)));
}
