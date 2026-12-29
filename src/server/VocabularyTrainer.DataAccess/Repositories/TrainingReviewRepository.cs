using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using VocabularyTrainer.Domain.Entities;
using VocabularyTrainer.Domain.Exceptions;
using VocabularyTrainer.Domain.Models;
using VocabularyTrainer.Domain.Repositories;

namespace VocabularyTrainer.DataAccess.Repositories
{
	internal sealed class TrainingReviewRepository(IVocabularyTrainerDbContext db, ISqlDialect dialect) : ITrainingReviewRepository
	{
		private const string ReviewConflict = "ReviewId has already been used for a different review.";

		public async Task ApplyOnceAsync(ReviewWordRequest request, Func<string, Task<string>> tryApplyAlgorithm)
		{
			try
			{
				await using var transaction = await db.Database.BeginTransactionAsync();

				var algorithmCode = await dialect.LockWordForReviewAsync(db, request);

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
					ReviewedAt = DateTime.UtcNow,
					TargetKind = request.Target,
					AnswerShown = request.AnswerShown,
					// A number from a newer client that means nothing here is not stored.
					GradeSource = request.GradeSource is { } source && Enum.IsDefined(source) ? source : null,
					ContentDate = await db.Words.Where(w => w.Id == request.WordId).Select(w => w.DateModified).SingleAsync()
				};

				review.PreviousState = await tryApplyAlgorithm(algorithmCode);

				if (review.PreviousState is null) return;

				db.TrainingReviews.Add(review);
				await db.SaveChangesAsync();
				await transaction.CommitAsync();
			}
			catch (DbUpdateException ex) when (dialect.IsUniqueViolation(ex))
			{
				// Concurrent reuse of the same key on two different words.
				throw new DuplicateKeyException(ReviewConflict, ex);
			}
			catch (Exception ex) when (ex is DbException or DbUpdateException)
			{
				throw new DatabaseException("Failed to record training review.", ex);
			}
		}

		public async Task<UndoOutcome> UndoAsync(int userId, Guid reviewId, Func<string, int, string, TargetKind, Task> restore)
		{
			try
			{
				await using var transaction = await db.Database.BeginTransactionAsync();

				var review = await FindAsync(userId, reviewId);

				if (review is null) return UndoOutcome.NotFound;

				var request = new ReviewWordRequest(review.WordId, userId, review.DictionaryId, review.Grade, reviewId);

				if (await dialect.LockWordForReviewAsync(db, request) is null) return UndoOutcome.NotFound;

				// Read again under the lock: a concurrent undo or review may have changed the history.
				review = await FindAsync(userId, reviewId);

				if (review is null) return UndoOutcome.NotFound;

				var target = review.TargetKind ?? TargetKind.Recognition;
				var hasLater = await db.TrainingReviews.Of(target).AnyAsync(r => r.WordId == review.WordId && r.Id > review.Id);

				if (hasLater || review.PreviousState is null) return UndoOutcome.Unavailable;

				await restore(review.AlgorithmCode, review.WordId, review.PreviousState, target);
				await db.TrainingReviews.Where(r => r.Id == review.Id).ExecuteDeleteAsync();
				await transaction.CommitAsync();

				return UndoOutcome.Undone;
			}
			catch (Exception ex) when (ex is DbException or DbUpdateException)
			{
				throw new DatabaseException("Failed to undo training review.", ex);
			}
		}

		public async Task<bool> IsAvailableAsync(int wordId, TargetKind target)
		{
			return await db.Words.Where(w => w.Id == wordId).For(db, target).AnyAsync();
		}

		public async Task<int> CountSinceAsync(int userId, int? dictionaryId, DateTime sinceUtc, TargetKind target)
		{
			try
			{
				var reviews = db.TrainingReviews.Where(r => r.UserId == userId && r.ReviewedAt >= sinceUtc).Of(target);

				if (dictionaryId.HasValue)
				{
					reviews = reviews.Where(r => r.DictionaryId == dictionaryId.Value);
				}

				return await reviews.CountAsync();
			}
			catch (DbException ex)
			{
				throw new DatabaseException("Failed to count training reviews.", ex);
			}
		}

		private Task<TrainingReview> FindAsync(int userId, Guid reviewId)
		{
			return db.TrainingReviews.AsNoTracking()
				.SingleOrDefaultAsync(r => r.UserId == userId && r.ReviewId == reviewId);
		}

		private async Task<bool> IsReplayAsync(ReviewWordRequest request)
		{
			var previous = await db.TrainingReviews.AsNoTracking()
				.Where(r => r.UserId == request.UserId && r.ReviewId == request.ReviewId)
				.SingleOrDefaultAsync();

			if (previous is null) return false;

			if (previous.WordId != request.WordId || previous.DictionaryId != request.DictionaryId
				|| previous.Grade != request.Grade
				|| (previous.TargetKind ?? TargetKind.Recognition) != request.Target)
			{
				throw new DuplicateKeyException(ReviewConflict);
			}

			return true;
		}
	}
}
