using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using VocabularyTrainer.Domain.Entities;
using VocabularyTrainer.Domain.Exceptions;
using VocabularyTrainer.Domain.Repositories;

namespace VocabularyTrainer.DataAccess.Repositories
{
	public class WordSm2ParamsRepository(IVocabularyTrainerDbContext dbContext)
		: IWordSm2ParamsRepository
	{
		public async Task<List<int>> GetDueIdsAsync(int userId, int? dictionaryId, int limit)
		{
			try
			{
				IQueryable<Word> q = dbContext.Words.AsNoTracking().Where(w => w.UserId == userId);
				if (dictionaryId.HasValue)
				{
					q = q.Where(w => w.DictionaryId == dictionaryId.Value);
				}

				var nowUtc = DateTime.UtcNow;

				return await q
					.Where(w => w.Sm2Params == null
					         || w.Sm2Params.NextDueAt == null
					         || w.Sm2Params.NextDueAt <= nowUtc)
					.OrderBy(w => w.Sm2Params != null && w.Sm2Params.NextDueAt != null ? 0 : 1)
					.ThenBy(w => w.Sm2Params != null ? w.Sm2Params.NextDueAt : null)
					.ThenBy(w => w.Id)
					.Take(limit)
					.Select(w => w.Id)
					.ToListAsync();
			}
			catch (SqlException ex)
			{
				throw new DatabaseException("Failed to load SM-2 candidate ids.", ex);
			}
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
			catch (SqlException ex)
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
			catch (SqlException ex)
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
			catch (SqlException ex)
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
			catch (Exception ex) when (ex is SqlException or DbUpdateException)
			{
				throw new DatabaseException("Failed to upsert SM-2 params.", ex);
			}
		}
	}
}
