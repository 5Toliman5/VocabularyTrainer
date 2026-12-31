using Microsoft.Extensions.DependencyInjection;
using VocabularyTrainer.Domain.Entities;
using VocabularyTrainer.Domain.Exceptions;
using VocabularyTrainer.Domain.Models;
using VocabularyTrainer.Domain.Models.Auth;
using VocabularyTrainer.Domain.Repositories;
using VocabularyTrainer.IntegrationTests.Support;

namespace VocabularyTrainer.IntegrationTests.DataAccessTests
{
	// A database without tables stands in for any server-side SQL failure.
	public class DatabaseFailureTests(SqlServerFixture server)
	{
		[Fact]
		public async Task Repositories_ReportSqlFailuresAsDatabaseException()
		{
			await using var services = DatabaseFixture.BuildServices(await server.CreateEmptyDatabaseAsync());
			await using var scope = services.CreateAsyncScope();
			T Get<T>() => (T)scope.ServiceProvider.GetService(typeof(T));

			var users = Get<IUserRepository>();
			var identities = Get<IUserIdentityRepository>();
			var tokens = Get<IRefreshTokenRepository>();
			var codes = Get<IVerificationCodeRepository>();
			var algorithms = Get<IAlgorithmRepository>();
			var dictionaries = Get<IDictionaryRepository>();
			var words = Get<IWordRepository>();
			var weights = Get<IWordWeightBasedParamsRepository>();
			var fsrs = Get<IWordFsrsParamsRepository>();
			var leitner = Get<IWordLeitnerParamsRepository>();
			var reminders = Get<IReminderSettingsRepository>();
			var reviews = Get<ITrainingReviewRepository>();
			var hash = DatabaseFixture.NewHash();
			var now = DateTime.UtcNow;

			Func<Task>[] operations =
			[
				() => users.GetByIdAsync(1),
				() => users.GetCredentialsByIdAsync(1),
				() => users.GetCredentialsByIdentityAsync("email", "a"),
				() => users.UpdatePasswordHashAsync(1, "h"),
				() => users.ReplacePasswordAsync(1, "h", null),
				() => users.UpdateDisplayNameAsync(1, "n"),
				() => identities.GetByUserAsync(1),
				() => identities.ExistsAsync("email", "a"),
				() => identities.DeleteUnlessLastAsync(1, 1),
				() => identities.TouchLastLoginAsync("email", "a"),
				() => tokens.GetByHashAsync(hash),
				() => tokens.IsActiveAsync(1, 1),
				() => tokens.RotateAsync(1, new NewRefreshToken(1, hash, "c", null, now, now)),
				() => tokens.RevokeAsync(1),
				() => tokens.RevokeAllForUserAsync(1),
				() => tokens.DeleteExpiredBeforeAsync(now),
				() => codes.TryReserveAsync(new NewVerificationCode("email", "a", VerificationPurpose.Register, hash, now, now), TimeSpan.Zero, 1),
				() => codes.DeleteAsync(1),
				() => codes.DeleteExpiredBeforeAsync(now),
				() => codes.GetLatestAsync("email", "a", VerificationPurpose.Register),
				() => codes.IncrementAttemptsAsync(1, 1),
				() => codes.ConsumeAsync(1, 1),
				() => algorithms.GetIdByCodeAsync("Fsrs"),
				() => dictionaries.GetAllAsync(1),
				() => dictionaries.GetByIdAsync(1, 1),
				() => dictionaries.UpdateAsync(new UpdateDictionaryRequest(1, 1, "n", null, "Fsrs"), 1),
				() => dictionaries.DeleteAsync(1, 1),
				() => words.GetByIdAsync(1, 1),
				() => words.GetAllAsync(1),
				() => words.GetPagedAsync(new GetWordsPagedRequest { UserId = 1 }),
				() => words.GetByIdsAsync(1, [1]),
				() => words.UpdateAsync(new UpdateWordRequest(1, 1, "v", [], now), "v"),
				() => words.DeleteAsync(1, 1),
				() => weights.GetCandidatePoolAsync(1, null, TargetKind.Recognition),
				() => weights.GetAsync(1, TargetKind.Recognition),
				() => weights.UpsertAsync(1, 1, TargetKind.Recognition),
				() => fsrs.GetDueIdsAsync(1, 1, 1, DateTime.UtcNow.Date, TargetKind.Recognition),
				() => fsrs.GetQueueCountsAsync(1, 1, DateTime.UtcNow.Date, TargetKind.Recognition),
				() => fsrs.GetEarlyIdsAsync(1, 1, 1, 0, TargetKind.Recognition),
				() => fsrs.GetNextDueAtAsync(1, 1, TargetKind.Recognition),
				() => fsrs.GetAsync(1, TargetKind.Recognition),
				() => fsrs.UpsertAsync(new WordFsrsParams { WordId = 1 }),
				() => fsrs.DeleteAsync(1, TargetKind.Recognition),
				() => leitner.GetDueDatesAsync(1, 1, now, TargetKind.Recognition),
				() => reminders.GetAsync(1),
				() => reminders.SaveAsync(new UserReminderSettings { UserId = 1 }),
				() => leitner.GetAsync(1, TargetKind.Recognition),
				() => leitner.UpsertAsync(new WordLeitnerParams { WordId = 1, Level = 1 }),
				() => leitner.DeleteAsync(1, TargetKind.Recognition),
				() => reviews.ApplyOnceAsync(new ReviewWordRequest(1, 1, 1, ReviewGrade.Good), _ => Task.FromResult("state")),
				() => reviews.UndoAsync(1, Guid.NewGuid(), (_, _, _, _) => Task.CompletedTask),
				() => reviews.CountSinceAsync(1, null, DateTime.UtcNow.Date, TargetKind.Recognition),
			];

			for (var index = 0; index < operations.Length; index++)
			{
				var exception = await Record.ExceptionAsync(operations[index]);
				Assert.True(exception is DatabaseException, $"Operation {index}: {exception?.GetType().Name ?? "no exception"}");
			}
		}
	}
}
