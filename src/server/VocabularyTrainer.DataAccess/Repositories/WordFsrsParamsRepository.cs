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
		public async Task<List<int>> GetDueIdsAsync(int userId, int dictionaryId, int limit, DateTime dayStartUtc)
		{
			try
			{
				var ids = await Due(userId, dictionaryId)
					.OrderBy(w => w.FsrsParams != null ? w.FsrsParams.NextDueAt : w.Sm2Params!.NextDueAt)
					.ThenBy(w => w.Id)
					.Take(limit)
					.Select(w => w.Id)
					.ToListAsync();

				if (ids.Count == limit) return ids;

				var allowed = await GetNewAllowanceAsync(userId, dictionaryId, dayStartUtc);
				var newIds = await New(userId, dictionaryId)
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

		public async Task<(int Due, int New)> GetQueueCountsAsync(int userId, int dictionaryId, DateTime dayStartUtc)
		{
			try
			{
				var due = await Due(userId, dictionaryId).CountAsync();
				var allowed = await GetNewAllowanceAsync(userId, dictionaryId, dayStartUtc);
				var fresh = await New(userId, dictionaryId).CountAsync();

				return (due, Math.Min(allowed, fresh));
			}
			catch (DbException ex)
			{
				throw new DatabaseException("Failed to count FSRS candidates.", ex);
			}
		}

		public async Task DeleteAsync(int wordId)
		{
			try
			{
				await dbContext.WordFsrsParams.Where(p => p.WordId == wordId).ExecuteDeleteAsync();
			}
			catch (DbException ex)
			{
				throw new DatabaseException("Failed to delete FSRS params.", ex);
			}
		}

		private IQueryable<Word> Owned(int userId, int dictionaryId)
		{
			return dbContext.Words.AsNoTracking()
				.Where(w => w.UserId == userId && w.DictionaryId == dictionaryId);
		}

		private IQueryable<Word> Due(int userId, int dictionaryId)
		{
			var nowUtc = DateTime.UtcNow;

			return Owned(userId, dictionaryId)
				.Where(w => (w.FsrsParams != null ? w.FsrsParams.NextDueAt : w.Sm2Params!.NextDueAt) <= nowUtc);
		}

		private IQueryable<Word> New(int userId, int dictionaryId)
		{
			return Owned(userId, dictionaryId)
				.Where(w => w.FsrsParams == null && (w.Sm2Params == null || w.Sm2Params.NextDueAt == null));
		}

		private async Task<int> GetNewAllowanceAsync(int userId, int dictionaryId, DateTime dayStartUtc)
		{
			var perDay = await dbContext.Dictionaries
				.Where(d => d.Id == dictionaryId && d.UserId == userId)
				.Select(d => d.NewWordsPerDay)
				.SingleOrDefaultAsync();

			var introduced = await dbContext.TrainingReviews
				.Where(r => r.UserId == userId && r.DictionaryId == dictionaryId && r.ReviewedAt >= dayStartUtc)
				.Where(r => r.AlgorithmCode == AlgorithmCodes.Fsrs && r.PreviousState == AlgorithmStates.None)
				.Select(r => r.WordId)
				.Distinct()
				.CountAsync();

			return Math.Max(0, perDay - introduced);
		}

		public async Task<List<int>> GetEarlyIdsAsync(int userId, int dictionaryId, int limit, int afterWordId)
		{
			try
			{
				return await dbContext.Words.AsNoTracking()
					.Where(word => word.UserId == userId && word.DictionaryId == dictionaryId && word.Id > afterWordId)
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

		public async Task<DateTime?> GetNextDueAtAsync(int userId, int dictionaryId)
		{
			try
			{
				return await dbContext.Words.AsNoTracking()
					.Where(word => word.UserId == userId && word.DictionaryId == dictionaryId)
					.MinAsync(word => word.FsrsParams != null ? word.FsrsParams.NextDueAt : word.Sm2Params!.NextDueAt);
			}
			catch (DbException ex)
			{
				throw new DatabaseException("Failed to load the next FSRS review date.", ex);
			}
		}

		public async Task<WordFsrsParams?> GetAsync(int wordId)
		{
			try
			{
				return await dbContext.WordFsrsParams
					.AsNoTracking()
					.SingleOrDefaultAsync(p => p.WordId == wordId);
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
					.Where(p => p.WordId == @params.WordId)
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
