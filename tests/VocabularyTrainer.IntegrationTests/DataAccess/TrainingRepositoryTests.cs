using VocabularyTrainer.Domain.Entities;
using VocabularyTrainer.Domain.Exceptions;
using VocabularyTrainer.Domain.Models;
using VocabularyTrainer.Domain.Repositories;
using Microsoft.Extensions.DependencyInjection;
using VocabularyTrainer.IntegrationTests.Support;

namespace VocabularyTrainer.IntegrationTests.DataAccessTests
{
	public class TrainingRepositoryTests(DatabaseFixture db) : IClassFixture<DatabaseFixture>
	{
		[Fact]
		public async Task WeightParams_AreInsertedThenUpdated()
		{
			var (userId, dictionaryId, wordId) = await SeedWordAsync();

			Assert.Null(await WeightAsync(wordId));
			await db.Run<IWordWeightBasedParamsRepository>(weights => weights.UpsertAsync(wordId, 3, TargetKind.Recognition));
			await db.Run<IWordWeightBasedParamsRepository>(weights => weights.UpsertAsync(wordId, 5, TargetKind.Recognition));

			Assert.Equal(5, (await WeightAsync(wordId)).Weight);
			Assert.Equal((wordId, (int?)5), Assert.Single(await PoolAsync(userId, dictionaryId)));
		}

		[Fact]
		public async Task CandidatePool_IncludesWordsWithoutWeightsAndRespectsTheScope()
		{
			var (userId, _, wordId) = await SeedWordAsync();
			var otherDictionary = await db.CreateDictionaryAsync(userId);
			var otherWord = await db.CreateWordAsync(userId, otherDictionary, "other");

			var everything = await PoolAsync(userId, null);
			var scoped = await PoolAsync(userId, otherDictionary);

			Assert.Equal([wordId, otherWord], everything.Select(entry => entry.WordId).Order());
			Assert.Equal((otherWord, (int?)null), Assert.Single(scoped));
		}

		[Fact]
		public async Task FsrsParams_AreInsertedThenUpdated()
		{
			var (_, _, wordId) = await SeedWordAsync();

			await UpsertFsrsAsync(wordId, DateTime.UtcNow.AddDays(1));
			await db.Run<IWordFsrsParamsRepository>(fsrs => fsrs.UpsertAsync(new WordFsrsParams
			{
				WordId = wordId, Stability = 3.5, Difficulty = 5, Lapses = 1,
			}));

			var stored = await db.Run<IWordFsrsParamsRepository, WordFsrsParams>(fsrs => fsrs.GetAsync(wordId, TargetKind.Recognition));
			Assert.Equal(3.5, stored.Stability);
			Assert.Equal(5, stored.Difficulty);
			Assert.Equal(1, stored.Lapses);
			Assert.Null(stored.NextDueAt);
		}

		[Fact]
		public async Task LeitnerParams_AreStoredQueuedAndDeletedWithTheWord()
		{
			var (userId, dictionaryId, wordId) = await SeedWordAsync(AlgorithmCodes.Leitner);

			Task SaveAsync(int level, int days) => db.Run<IWordLeitnerParamsRepository>(leitner => leitner.UpsertAsync(
				new WordLeitnerParams { WordId = wordId, Level = level, NextDueAt = DateTime.UtcNow.AddDays(days) }));

			await SaveAsync(1, 1);
			await SaveAsync(5, -1);

			var stored = await db.Run<IWordLeitnerParamsRepository, WordLeitnerParams>(leitner => leitner.GetAsync(wordId, TargetKind.Recognition));
			var due = await db.Run<IWordLeitnerParamsRepository, List<int>>(leitner =>
				leitner.GetDueIdsAsync(userId, dictionaryId, 10, DateTime.UtcNow.Date, TargetKind.Recognition));
			var next = await db.Run<IWordLeitnerParamsRepository, DateTime?>(leitner =>
				leitner.GetNextDueAtAsync(userId, dictionaryId, TargetKind.Recognition));
			Assert.Equal(5, stored.Level);
			Assert.Equal([wordId], due);
			Assert.NotNull(next);

			await Assert.ThrowsAsync<DatabaseException>(() => SaveAsync(6, 1));

			await SqlServerFixture.ExecuteAsync(db.ConnectionString, $"DELETE FROM dbo.Words WHERE ID = {wordId}");
			Assert.Equal(0, await SqlServerFixture.ScalarAsync<int>(db.ConnectionString, "SELECT COUNT(*) FROM dbo.WordLeitnerParams"));
		}

		[Fact]
		public async Task DueIds_PutOverdueWordsFirstAndSkipFutureOnes()
		{
			var (userId, dictionaryId, fresh) = await SeedWordAsync();
			var overdue = await db.CreateWordAsync(userId, dictionaryId, "overdue");
			var mostOverdue = await db.CreateWordAsync(userId, dictionaryId, "most overdue");
			var future = await db.CreateWordAsync(userId, dictionaryId, "future");
			await UpsertFsrsAsync(overdue, DateTime.UtcNow.AddDays(-1));
			await UpsertFsrsAsync(mostOverdue, DateTime.UtcNow.AddDays(-5));
			await UpsertFsrsAsync(future, DateTime.UtcNow.AddDays(5));

			var due = await db.Run<IWordFsrsParamsRepository, List<int>>(fsrs => fsrs.GetDueIdsAsync(userId, dictionaryId, 10, DateTime.UtcNow.Date, TargetKind.Recognition));
			var limited = await db.Run<IWordFsrsParamsRepository, List<int>>(fsrs => fsrs.GetDueIdsAsync(userId, dictionaryId, 1, DateTime.UtcNow.Date, TargetKind.Recognition));

			Assert.Equal([mostOverdue, overdue, fresh], due);
			Assert.Equal([mostOverdue], limited);
		}

		[Fact]
		public async Task EarlyIds_ContinueAfterTheGivenWord()
		{
			var (userId, dictionaryId, first) = await SeedWordAsync();
			var second = await db.CreateWordAsync(userId, dictionaryId, "second");
			var third = await db.CreateWordAsync(userId, dictionaryId, "third");

			var next = await db.Run<IWordFsrsParamsRepository, List<int>>(fsrs => fsrs.GetEarlyIdsAsync(userId, dictionaryId, 1, first, TargetKind.Recognition));
			var rest = await db.Run<IWordFsrsParamsRepository, List<int>>(fsrs => fsrs.GetEarlyIdsAsync(userId, dictionaryId, 10, second, TargetKind.Recognition));

			Assert.Equal([second], next);
			Assert.Equal([third], rest);
		}

		[Fact]
		public async Task NextDueAt_IsTheEarliestScheduledDate()
		{
			var (userId, dictionaryId, first) = await SeedWordAsync();
			var second = await db.CreateWordAsync(userId, dictionaryId, "second");

			Assert.Null(await NextDueAsync(userId, dictionaryId));

			var earliest = DateTime.UtcNow.AddDays(1);
			await UpsertFsrsAsync(first, earliest.AddDays(3));
			await UpsertFsrsAsync(second, earliest);

			Assert.Equal(earliest, await NextDueAsync(userId, dictionaryId));
		}

		[Fact]
		public async Task Review_IsAppliedOnceForARepeatedId()
		{
			var (userId, dictionaryId, wordId) = await SeedWordAsync(AlgorithmCodes.Fsrs);
			var request = new ReviewWordRequest(wordId, userId, dictionaryId, ReviewGrade.Good, Guid.NewGuid());
			var applied = new List<string>();

			await ApplyAsync(request, applied);
			await ApplyAsync(request, applied);

			Assert.Equal([AlgorithmCodes.Fsrs], applied);
			Assert.Equal(1, await ReviewCountAsync(wordId));
		}

		[Fact]
		public async Task Review_ReusingAnIdForADifferentAnswer_ThrowsDuplicateKey()
		{
			var (userId, dictionaryId, wordId) = await SeedWordAsync();
			var request = new ReviewWordRequest(wordId, userId, dictionaryId, ReviewGrade.Good, Guid.NewGuid());
			await ApplyAsync(request, []);

			await Assert.ThrowsAsync<DuplicateKeyException>(() => ApplyAsync(request with { Grade = ReviewGrade.Again }, []));
		}

		[Fact]
		public async Task Review_WithoutAnId_IsRecordedEveryTime()
		{
			var (userId, dictionaryId, wordId) = await SeedWordAsync();
			var request = new ReviewWordRequest(wordId, userId, dictionaryId, ReviewGrade.Good);

			await ApplyAsync(request, []);
			await ApplyAsync(request, []);

			Assert.Equal(2, await ReviewCountAsync(wordId));
		}

		[Fact]
		public async Task Review_ThatIsRejected_RollsBackStateAndHistory()
		{
			var (userId, dictionaryId, wordId) = await SeedWordAsync();
			var request = new ReviewWordRequest(wordId, userId, dictionaryId, ReviewGrade.Good, Guid.NewGuid());
			await using var services = DatabaseFixture.BuildServices(db.ConnectionString);
			await using var scope = services.CreateAsyncScope();
			var reviews = scope.ServiceProvider.GetRequiredService<ITrainingReviewRepository>();
			var weights = scope.ServiceProvider.GetRequiredService<IWordWeightBasedParamsRepository>();

			await reviews.ApplyOnceAsync(request, async _ =>
			{
				await weights.UpsertAsync(wordId, 9, TargetKind.Recognition);
				return null;
			});

			Assert.Null(await WeightAsync(wordId));
			Assert.Equal(0, await ReviewCountAsync(wordId));
		}

		[Fact]
		public async Task Review_OfAWordOutsideTheDictionaryOrAccount_ThrowsNotFound()
		{
			var (userId, dictionaryId, wordId) = await SeedWordAsync();
			var otherDictionary = await db.CreateDictionaryAsync(userId);
			var stranger = await db.CreateUserAsync();

			await Assert.ThrowsAsync<EntityNotFoundException>(() =>
				ApplyAsync(new ReviewWordRequest(wordId, userId, otherDictionary, ReviewGrade.Good), []));
			await Assert.ThrowsAsync<EntityNotFoundException>(() =>
				ApplyAsync(new ReviewWordRequest(wordId, stranger, dictionaryId, ReviewGrade.Good), []));
		}

		[Fact]
		public async Task Undo_RemovesOnlyTheLatestReviewOfTheUsersWord()
		{
			var (userId, dictionaryId, wordId) = await SeedWordAsync();
			var stranger = await db.CreateUserAsync();
			var first = new ReviewWordRequest(wordId, userId, dictionaryId, ReviewGrade.Good, Guid.NewGuid());
			var second = first with { ReviewId = Guid.NewGuid() };
			await ApplyAsync(first, []);
			await ApplyAsync(second, []);

			Assert.Equal(UndoOutcome.Unavailable, await UndoAsync(userId, first.ReviewId!.Value));
			Assert.Equal(UndoOutcome.NotFound, await UndoAsync(stranger, second.ReviewId!.Value));
			Assert.Equal(UndoOutcome.NotFound, await UndoAsync(userId, Guid.NewGuid()));
			Assert.Equal(UndoOutcome.Undone, await UndoAsync(userId, second.ReviewId!.Value));
			Assert.Equal(1, await ReviewCountAsync(wordId));
		}

		[Fact]
		public async Task DueIds_LimitNewWordsPerDayAndReturnTheSlotAfterUndo()
		{
			var (userId, dictionaryId, first) = await SeedWordAsync(AlgorithmCodes.Fsrs);
			await db.CreateWordAsync(userId, dictionaryId, "second");
			await SqlServerFixture.ScalarAsync<int>(db.ConnectionString,
				$"UPDATE dbo.Dictionaries SET NewWordsPerDay = 1 WHERE Id = {dictionaryId}; SELECT 1");
			var request = new ReviewWordRequest(first, userId, dictionaryId, ReviewGrade.Good, Guid.NewGuid());

			Assert.Single(await DueAsync(userId, dictionaryId));

			await db.Run<ITrainingReviewRepository>(reviews => reviews.ApplyOnceAsync(request, async _ => AlgorithmStates.None));
			await UpsertFsrsAsync(first, DateTime.UtcNow.AddDays(1));

			Assert.Empty(await DueAsync(userId, dictionaryId));

			await UndoAsync(userId, request.ReviewId!.Value);

			Assert.Single(await DueAsync(userId, dictionaryId));
		}

		[Fact]
		public async Task AReview_StoresHowItWasAnswered()
		{
			var (userId, dictionaryId, wordId) = await SeedWordAsync();
			var request = new ReviewWordRequest(wordId, userId, dictionaryId, ReviewGrade.Good, Guid.NewGuid(), false, GradeSource.Quick);

			await db.Run<ITrainingReviewRepository>(reviews => reviews.ApplyOnceAsync(request, async _ => AlgorithmStates.None));

			Assert.Equal(1, await SqlServerFixture.ScalarAsync<int>(db.ConnectionString, $"""
				SELECT COUNT(*) FROM dbo.TrainingReviews r JOIN dbo.Words w ON w.ID = r.WordId
				WHERE r.WordId = {wordId} AND r.TargetKind = 0 AND r.AnswerShown = 0 AND r.GradeSource = 0 AND r.ContentDate = w.DateModified
				"""));
		}

		private Task<List<int>> DueAsync(int userId, int dictionaryId) =>
			db.Run<IWordFsrsParamsRepository, List<int>>(fsrs => fsrs.GetDueIdsAsync(userId, dictionaryId, 10, DateTime.UtcNow.Date, TargetKind.Recognition));

		private Task<UndoOutcome> UndoAsync(int userId, Guid reviewId) =>
			db.Run<ITrainingReviewRepository, UndoOutcome>(reviews => reviews.UndoAsync(userId, reviewId, (_, _, _, _) => Task.CompletedTask));

		private async Task<(int UserId, int DictionaryId, int WordId)> SeedWordAsync(string algorithm = AlgorithmCodes.WeightBased)
		{
			var userId = await db.CreateUserAsync();
			var dictionaryId = await db.CreateDictionaryAsync(userId, algorithm: algorithm);
			var wordId = await db.CreateWordAsync(userId, dictionaryId, "word");

			return (userId, dictionaryId, wordId);
		}

		private Task<WordWeightBasedParams> WeightAsync(int wordId) =>
			db.Run<IWordWeightBasedParamsRepository, WordWeightBasedParams>(weights => weights.GetAsync(wordId, TargetKind.Recognition));

		private Task<List<(int WordId, int? Weight)>> PoolAsync(int userId, int? dictionaryId) =>
			db.Run<IWordWeightBasedParamsRepository, List<(int WordId, int? Weight)>>(weights =>
				weights.GetCandidatePoolAsync(userId, dictionaryId, TargetKind.Recognition));

		private Task UpsertFsrsAsync(int wordId, DateTime nextDueAt) =>
			db.Run<IWordFsrsParamsRepository>(fsrs => fsrs.UpsertAsync(new WordFsrsParams { WordId = wordId, NextDueAt = nextDueAt }));

		private Task<DateTime?> NextDueAsync(int userId, int dictionaryId) =>
			db.Run<IWordFsrsParamsRepository, DateTime?>(fsrs => fsrs.GetNextDueAtAsync(userId, dictionaryId, TargetKind.Recognition));

		private Task ApplyAsync(ReviewWordRequest request, List<string> applied) =>
			db.Run<ITrainingReviewRepository>(reviews => reviews.ApplyOnceAsync(request, code =>
			{
				applied.Add(code);
				return Task.FromResult(AlgorithmStates.None);
			}));

		private Task<int> ReviewCountAsync(int wordId) =>
			SqlServerFixture.ScalarAsync<int>(db.ConnectionString, $"SELECT COUNT(*) FROM dbo.TrainingReviews WHERE WordId = {wordId}");
	}
}
