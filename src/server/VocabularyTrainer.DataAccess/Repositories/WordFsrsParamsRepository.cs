using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using VocabularyTrainer.Domain.Entities;
using VocabularyTrainer.Domain.Exceptions;
using VocabularyTrainer.Domain.Models;
using VocabularyTrainer.Domain.Repositories;

namespace VocabularyTrainer.DataAccess.Repositories
{
	public class WordFsrsParamsRepository(IVocabularyTrainerDbContext dbContext)
		: IWordFsrsParamsRepository
	{
		public async Task<List<int>> GetDueIdsAsync(int userId, int dictionaryId, int limit, DateTime dayStartUtc, TargetKind target)
		{
			try
			{
				var ids = await Due(userId, dictionaryId, target)
					.OrderBy(w => w.FsrsParams.Any(p => p.TargetKind == target)
					? w.FsrsParams.Where(p => p.TargetKind == target).Select(p => p.NextDueAt).FirstOrDefault()
					: w.Sm2Params.Where(p => p.TargetKind == target).Select(p => p.NextDueAt).FirstOrDefault())
					.ThenBy(w => w.Id)
					.Take(limit)
					.Select(w => w.Id)
					.ToListAsync();

				if (ids.Count == limit) return ids;

				var allowed = await GetNewAllowanceAsync(userId, dictionaryId, dayStartUtc, target);
				var newIds = await New(userId, dictionaryId, target)
					.OrderBy(w => w.Id)
					.Take(Math.Min(allowed, limit - ids.Count))
					.Select(w => w.Id)
					.ToListAsync();

				ids.AddRange(newIds);
				return ids;
			}
			catch (DbException ex)
			{
				throw new DatabaseException("Failed to load FSRS candidate ids.", ex);
			}
		}

		public async Task<(int Due, int New)> GetQueueCountsAsync(int userId, int dictionaryId, DateTime dayStartUtc, TargetKind target)
		{
			try
			{
				var due = await Due(userId, dictionaryId, target).CountAsync();
				var allowed = await GetNewAllowanceAsync(userId, dictionaryId, dayStartUtc, target);
				var fresh = await New(userId, dictionaryId, target).CountAsync();

				return (due, Math.Min(allowed, fresh));
			}
			catch (DbException ex)
			{
				throw new DatabaseException("Failed to count FSRS candidates.", ex);
			}
		}

		public async Task DeleteAsync(int wordId, TargetKind target)
		{
			try
			{
				await dbContext.WordFsrsParams.Where(p => p.WordId == wordId && p.TargetKind == target).ExecuteDeleteAsync();
			}
			catch (DbException ex)
			{
				throw new DatabaseException("Failed to delete FSRS params.", ex);
			}
		}

		private IQueryable<Word> Owned(int userId, int dictionaryId, TargetKind target)
		{
			return dbContext.Words.AsNoTracking()
				.Where(w => w.UserId == userId && w.DictionaryId == dictionaryId)
				.For(dbContext, target);
		}

		private IQueryable<Word> Due(int userId, int dictionaryId, TargetKind target)
		{
			var nowUtc = DateTime.UtcNow;

			return Owned(userId, dictionaryId, target)
				.Where(w => (w.FsrsParams.Any(p => p.TargetKind == target)
					? w.FsrsParams.Where(p => p.TargetKind == target).Select(p => p.NextDueAt).FirstOrDefault()
					: w.Sm2Params.Where(p => p.TargetKind == target).Select(p => p.NextDueAt).FirstOrDefault()) <= nowUtc);
		}

		private IQueryable<Word> New(int userId, int dictionaryId, TargetKind target)
		{
			return Owned(userId, dictionaryId, target)
				.Where(w => !w.FsrsParams.Any(p => p.TargetKind == target) && !w.Sm2Params.Any(p => p.TargetKind == target && p.NextDueAt != null));
		}

		private async Task<int> GetNewAllowanceAsync(int userId, int dictionaryId, DateTime dayStartUtc, TargetKind target)
		{
			var perDay = await dbContext.Dictionaries
				.Where(d => d.Id == dictionaryId && d.UserId == userId)
				.Select(d => d.NewWordsPerDay)
				.SingleOrDefaultAsync();

			var introduced = await dbContext.TrainingReviews
				.Where(r => r.UserId == userId && r.DictionaryId == dictionaryId && r.ReviewedAt >= dayStartUtc)
				.Of(target)
				.Where(r => r.AlgorithmCode == AlgorithmCodes.Fsrs && r.PreviousState == AlgorithmStates.None)
				.Select(r => r.WordId)
				.Distinct()
				.CountAsync();

			return Math.Max(0, perDay - introduced);
		}

		public async Task<List<int>> GetEarlyIdsAsync(int userId, int dictionaryId, int limit, int afterWordId, TargetKind target)
		{
			try
			{
				return await dbContext.Words.AsNoTracking()
					.Where(word => word.UserId == userId && word.DictionaryId == dictionaryId && word.Id > afterWordId)
					.For(dbContext, target)
					.OrderBy(word => word.Id)
					.Take(limit)
					.Select(word => word.Id)
					.ToListAsync();
			}
			catch (DbException ex)
			{
				throw new DatabaseException("Failed to load FSRS candidate ids.", ex);
			}
		}

		public async Task<DateTime?> GetNextDueAtAsync(int userId, int dictionaryId, TargetKind target)
		{
			try
			{
				return await dbContext.Words.AsNoTracking()
					.Where(word => word.UserId == userId && word.DictionaryId == dictionaryId)
					.For(dbContext, target)
					.MinAsync(w => w.FsrsParams.Any(p => p.TargetKind == target)
					? w.FsrsParams.Where(p => p.TargetKind == target).Select(p => p.NextDueAt).FirstOrDefault()
					: w.Sm2Params.Where(p => p.TargetKind == target).Select(p => p.NextDueAt).FirstOrDefault());
			}
			catch (DbException ex)
			{
				throw new DatabaseException("Failed to load the next FSRS review date.", ex);
			}
		}

		public async Task<WordFsrsParams?> GetAsync(int wordId, TargetKind target)
		{
			try
			{
				return await dbContext.WordFsrsParams
					.AsNoTracking()
					.SingleOrDefaultAsync(p => p.WordId == wordId && p.TargetKind == target);
			}
			catch (DbException ex)
			{
				throw new DatabaseException("Failed to load FSRS params.", ex);
			}
		}

		public async Task UpsertAsync(WordFsrsParams @params)
		{
			try
			{
				var rows = await dbContext.WordFsrsParams
					.Where(p => p.WordId == @params.WordId && p.TargetKind == @params.TargetKind)
					.ExecuteUpdateAsync(s => s
						.SetProperty(p => p.Stability, @params.Stability)
						.SetProperty(p => p.Difficulty, @params.Difficulty)
						.SetProperty(p => p.Lapses, @params.Lapses)
						.SetProperty(p => p.LastReviewedAt, @params.LastReviewedAt)
						.SetProperty(p => p.NextDueAt, @params.NextDueAt));

				if (rows > 0)
				{
					return;
				}

				dbContext.WordFsrsParams.Add(@params);

				await dbContext.SaveChangesAsync();
			}
			catch (Exception ex) when (ex is DbException or DbUpdateException)
			{
				throw new DatabaseException("Failed to upsert FSRS params.", ex);
			}
		}
	}
}
