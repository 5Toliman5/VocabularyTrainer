using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using VocabularyTrainer.Domain.Entities;
using VocabularyTrainer.Domain.Exceptions;
using VocabularyTrainer.Domain.Models;
using VocabularyTrainer.Domain.Repositories;

namespace VocabularyTrainer.DataAccess.Repositories
{
	public class WordSm2ParamsRepository(IVocabularyTrainerDbContext dbContext)
		: IWordSm2ParamsRepository
	{
		public async Task<List<int>> GetDueIdsAsync(int userId, int dictionaryId, int limit, DateTime dayStartUtc)
		{
			try
			{
				var ids = await Due(userId, dictionaryId)
					.OrderBy(w => w.Sm2Params!.NextDueAt)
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
				throw new DatabaseException("Failed to load SM-2 candidate ids.", ex);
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
				throw new DatabaseException("Failed to count SM-2 candidates.", ex);
			}
		}

		public async Task DeleteAsync(int wordId)
		{
			try
			{
				await dbContext.WordSm2Params.Where(p => p.WordId == wordId).ExecuteDeleteAsync();
			}
			catch (DbException ex)
			{
				throw new DatabaseException("Failed to delete SM-2 params.", ex);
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
				.Where(w => w.Sm2Params != null && w.Sm2Params.NextDueAt != null && w.Sm2Params.NextDueAt <= nowUtc);
		}

		private IQueryable<Word> New(int userId, int dictionaryId)
		{
			return Owned(userId, dictionaryId)
				.Where(w => w.Sm2Params == null || w.Sm2Params.NextDueAt == null);
		}

		private async Task<int> GetNewAllowanceAsync(int userId, int dictionaryId, DateTime dayStartUtc)
		{
			var perDay = await dbContext.Dictionaries
				.Where(d => d.Id == dictionaryId && d.UserId == userId)
				.Select(d => d.NewWordsPerDay)
				.SingleOrDefaultAsync();

			var introduced = await dbContext.TrainingReviews
				.Where(r => r.UserId == userId && r.DictionaryId == dictionaryId && r.ReviewedAt >= dayStartUtc)
				.Where(r => r.AlgorithmCode == AlgorithmCodes.Sm2 && r.PreviousState == AlgorithmStates.None)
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
				throw new DatabaseException("Failed to load SM-2 candidate ids.", ex);
			}
		}

		public async Task<DateTime?> GetNextDueAtAsync(int userId, int dictionaryId)
		{
			try
			{
				return await dbContext.Words.AsNoTracking()
					.Where(word => word.UserId == userId && word.DictionaryId == dictionaryId && word.Sm2Params != null)
					.MinAsync(word => word.Sm2Params!.NextDueAt);
			}
			catch (DbException ex)
			{
				throw new DatabaseException("Failed to load the next SM-2 review date.", ex);
			}
		}

		public async Task<WordSm2Params?> GetAsync(int wordId)
		{
			try
			{
				return await dbContext.WordSm2Params
					.AsNoTracking()
					.SingleOrDefaultAsync(p => p.WordId == wordId);
			}
			catch (DbException ex)
			{
				throw new DatabaseException("Failed to load SM-2 params.", ex);
			}
		}

		public async Task UpsertAsync(WordSm2Params @params)
		{
			try
			{
				var rows = await dbContext.WordSm2Params
					.Where(p => p.WordId == @params.WordId)
					.ExecuteUpdateAsync(s => s
						.SetProperty(p => p.Repetitions, @params.Repetitions)
						.SetProperty(p => p.IntervalDays, @params.IntervalDays)
						.SetProperty(p => p.EaseFactor, @params.EaseFactor)
						.SetProperty(p => p.Lapses, @params.Lapses)
						.SetProperty(p => p.LastReviewedAt, @params.LastReviewedAt)
						.SetProperty(p => p.NextDueAt, @params.NextDueAt));

				if (rows > 0)
				{
					return;
				}

				dbContext.WordSm2Params.Add(@params);

				await dbContext.SaveChangesAsync();
			}
			catch (Exception ex) when (ex is DbException or DbUpdateException)
			{
				throw new DatabaseException("Failed to upsert SM-2 params.", ex);
			}
		}
	}
}
