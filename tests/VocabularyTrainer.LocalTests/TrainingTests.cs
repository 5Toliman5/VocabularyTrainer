using Common;
using Common.Wrappers;
using Microsoft.EntityFrameworkCore;
using VocabularyTrainer.DataAccess;
using VocabularyTrainer.Domain.Entities;
using VocabularyTrainer.Application.Abstractions;
using VocabularyTrainer.Domain.Models;
using VocabularyTrainer.Domain.Repositories;

namespace VocabularyTrainer.LocalTests;

public class TrainingTests
{
	[Fact]
	public async Task WeightBased_AppliesAReviewOnceAndUndoesIt()
	{
		await using var database = await LocalDatabase.CreateAsync();
		var dictionary = await database.NewDictionaryAsync();
		var word = (await database.AddWordAsync(dictionary, "book")).Value;
		var review = new ReviewWordRequest(word, database.UserId, dictionary, ReviewGrade.Again, Guid.NewGuid());

		Task<int?> Weight() => database.Run<IWordWeightBasedParamsRepository, int?>(async repository =>
			(await repository.GetAsync(word))?.Weight);

		Assert.True((await ReviewAsync(database, review)).Successful);
		var reviewed = await Weight();
		Assert.True((await ReviewAsync(database, review)).Successful);

		Assert.NotNull(reviewed);
		Assert.Equal(reviewed, await Weight());

		var conflict = await ReviewAsync(database, review with { Grade = ReviewGrade.Good });
		Assert.Equal(ErrorCodes.Training.ReviewConflict, conflict.ErrorCode);

		var undone = await database.Run<IApiTrainingService, Result>(service =>
			service.UndoReviewAsync(database.UserId, review.ReviewId!.Value));

		Assert.True(undone.Successful, undone.ErrorMessage);
		Assert.Null(await Weight());
	}

	[Fact]
	public async Task Sm2_CountsTheQueueAndSchedulesTheNextReview()
	{
		await using var database = await LocalDatabase.CreateAsync();
		var dictionary = await database.NewDictionaryAsync(algorithm: AlgorithmCodes.Sm2);
		var word = (await database.AddWordAsync(dictionary, "book")).Value;
		var scope = DictionaryScope.Single(dictionary);

		Task<TrainingStatus> Status() => database.Run<IApiTrainingService, TrainingStatus>(async service =>
			(await service.GetStatusAsync(database.UserId, scope)).Value);

		Task<List<WordDto>> Cards() => database.Run<IApiTrainingService, List<WordDto>>(async service =>
			(await service.GetCandidatesAsync(database.UserId, scope, 10)).Value);

		Assert.Equal(word, Assert.Single(await Cards()).Id);
		Assert.Equal(1, (await Status()).NewCount);

		Assert.True((await ReviewAsync(database, new ReviewWordRequest(word, database.UserId, dictionary, ReviewGrade.Good, Guid.NewGuid()))).Successful);
		var after = await Status();

		Assert.Empty(await Cards());
		Assert.Equal(1, after.ReviewedToday);
		Assert.True(after.NextDueAt > DateTime.UtcNow);
		Assert.Equal(DateTimeKind.Utc, after.NextDueAt!.Value.Kind);
	}

	[Fact]
	public async Task History_KeepsWhatWasAnsweredAndHow()
	{
		await using var database = await LocalDatabase.CreateAsync();
		var dictionary = await database.NewDictionaryAsync();
		var word = (await database.AddWordAsync(dictionary, "book")).Value;
		var first = new ReviewWordRequest(word, database.UserId, dictionary, ReviewGrade.Good, Guid.NewGuid(), true, GradeSource.Chosen);

		Task<List<TrainingReview>> History() => database.Run<VocabularyTrainerDbContext, List<TrainingReview>>(context =>
			context.TrainingReviews.AsNoTracking().OrderBy(review => review.Id).ToListAsync());

		Assert.True((await ReviewAsync(database, first)).Successful);
		var asked = (await database.WordAsync(word)).DateModified;
		Assert.True((await ReviewAsync(database, first with { AnswerShown = false, GradeSource = GradeSource.Quick })).Successful);

		var stored = Assert.Single(await History());
		Assert.Equal((TargetKind.Recognition, true, GradeSource.Chosen), (stored.TargetKind, stored.AnswerShown, stored.GradeSource));
		Assert.Equal(asked, stored.ContentDate);

		var edited = await database.Run<IApiWordService, Result>(service =>
			service.UpdateAsync(new UpdateWordRequest(word, database.UserId, "books", [new WordTranslationDto("translation")], asked)));
		Assert.True(edited.Successful, edited.ErrorMessage);
		Assert.True((await ReviewAsync(database, new ReviewWordRequest(word, database.UserId, dictionary, ReviewGrade.Good, Guid.NewGuid(), GradeSource: (GradeSource)99))).Successful);

		var history = await History();
		Assert.Equal(asked, history[0].ContentDate);
		Assert.True(history[1].ContentDate > asked);
		Assert.Null(history[1].AnswerShown);
		Assert.Null(history[1].GradeSource);
	}

	private static Task<Result> ReviewAsync(LocalDatabase database, ReviewWordRequest request) =>
		database.Run<IApiTrainingService, Result>(service => service.ApplyReviewAsync(request));
}
