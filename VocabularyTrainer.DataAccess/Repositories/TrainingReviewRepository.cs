using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using VocabularyTrainer.Domain.Entities;
using VocabularyTrainer.Domain.Exceptions;
using VocabularyTrainer.Domain.Models;
using VocabularyTrainer.Domain.Repositories;

namespace VocabularyTrainer.DataAccess.Repositories
{
	internal sealed class TrainingReviewRepository(IVocabularyTrainerDbContext db) : ITrainingReviewRepository
	{
		private const string ReviewConflict = "ReviewId has already been used for a different review.";

		public async Task ApplyOnceAsync(ReviewWordRequest request, Func<string, Task<bool>> tryApplyAlgorithm)
		{
			try
			{
				await using var transaction = await db.Database.BeginTransactionAsync();

				var algorithmCode = await LockWordAsync(request);

				if (algorithmCode is null)
				{
					throw new EntityNotFoundException("Word not found in this dictionary.");
				}

				if (request.ReviewId.HasValue && await IsReplayAsync(request)) return;

				var review = new TrainingReview
				{
					ReviewId = request.ReviewId ?? Guid.NewGuid(),
					UserId = request.UserId,
					WordId = request.WordId,
					DictionaryId = request.DictionaryId,
					AlgorithmCode = algorithmCode,
					Grade = request.Grade,
					ReviewedAt = DateTime.UtcNow
				};

				if (!await tryApplyAlgorithm(algorithmCode)) return;

				db.TrainingReviews.Add(review);
				await db.SaveChangesAsync();
				await transaction.CommitAsync();
			}
			catch (DbUpdateException ex) when (SqlServerDbErrors.IsUniqueViolation(ex))
			{
				// Concurrent reuse of the same key on two different words.
				throw new DuplicateKeyException(ReviewConflict, ex);
			}
			catch (Exception ex) when (ex is SqlException or DbUpdateException)
			{
				throw new DatabaseException("Failed to record training review.", ex);
			}
		}

		private Task<string?> LockWordAsync(ReviewWordRequest request)
		{
			// The word exists even on the first review, when there is no algorithm state to lock yet.
			FormattableString query = $"""
				SELECT a.Code AS [Value]
				FROM dbo.Words AS w WITH (UPDLOCK)
				JOIN dbo.Dictionaries AS d WITH (HOLDLOCK) ON d.ID = w.DictionaryId
				JOIN dbo.Algorithms AS a ON a.ID = d.AlgorithmId
				WHERE w.ID = {request.WordId} AND w.UserId = {request.UserId}
					AND d.ID = {request.DictionaryId} AND d.UserId = {request.UserId}
				""";

			return db.Database.SqlQuery<string>(query).SingleOrDefaultAsync();
		}

		private async Task<bool> IsReplayAsync(ReviewWordRequest request)
		{
			var previous = await db.TrainingReviews.AsNoTracking()
				.Where(r => r.UserId == request.UserId && r.ReviewId == request.ReviewId)
				.SingleOrDefaultAsync();

			if (previous is null) return false;

			if (previous.WordId != request.WordId || previous.DictionaryId != request.DictionaryId
				|| previous.Grade != request.Grade)
			{
				throw new DuplicateKeyException(ReviewConflict);
			}

			return true;
		}
	}
}
