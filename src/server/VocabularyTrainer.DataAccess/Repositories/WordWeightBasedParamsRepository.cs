using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using VocabularyTrainer.Domain.Entities;
using VocabularyTrainer.Domain.Exceptions;
using VocabularyTrainer.Domain.Models;
using VocabularyTrainer.Domain.Repositories;

namespace VocabularyTrainer.DataAccess.Repositories
{
	public class WordWeightBasedParamsRepository(IVocabularyTrainerDbContext dbContext)
		: IWordWeightBasedParamsRepository
	{
		public async Task<List<(int WordId, int? Weight)>> GetCandidatePoolAsync(int userId, int? dictionaryId, TargetKind target)
		{
			try
			{
				IQueryable<Word> q = dbContext.Words.AsNoTracking().Where(w => w.UserId == userId).For(dbContext, target);
				if (dictionaryId.HasValue)
				{
					q = q.Where(w => w.DictionaryId == dictionaryId.Value);
				}

				var rows = await q
					.Select(w => new
					{
						w.Id,
						Weight = w.WeightBasedParams.Where(p => p.TargetKind == target).Select(p => (int?)p.Weight).FirstOrDefault(),
					})
					.ToListAsync();

				return rows.Select(x => (x.Id, x.Weight)).ToList();
			}
			catch (DbException ex)
			{
				throw new DatabaseException("Failed to load weight-based candidate pool.", ex);
			}
		}

		public async Task<WordWeightBasedParams?> GetAsync(int wordId, TargetKind target)
		{
			try
			{
				return await dbContext.WordWeightBasedParams
					.AsNoTracking()
					.SingleOrDefaultAsync(p => p.WordId == wordId && p.TargetKind == target);
			}
			catch (DbException ex)
			{
				throw new DatabaseException("Failed to load weight-based params.", ex);
			}
		}

		public async Task DeleteAsync(int wordId, TargetKind target)
		{
			try
			{
				await dbContext.WordWeightBasedParams.Where(p => p.WordId == wordId && p.TargetKind == target).ExecuteDeleteAsync();
			}
			catch (DbException ex)
			{
				throw new DatabaseException("Failed to delete weight-based params.", ex);
			}
		}

		public async Task UpsertAsync(int wordId, int weight, TargetKind target)
		{
			try
			{
				var rows = await dbContext.WordWeightBasedParams
					.Where(p => p.WordId == wordId && p.TargetKind == target)
					.ExecuteUpdateAsync(s => s.SetProperty(p => p.Weight, weight));

				if (rows > 0)
				{
					return;
				}

				dbContext.WordWeightBasedParams.Add(new WordWeightBasedParams { WordId = wordId, TargetKind = target, Weight = weight });

				await dbContext.SaveChangesAsync();
			}
			catch (Exception ex) when (ex is DbException or DbUpdateException)
			{
				throw new DatabaseException("Failed to upsert weight-based params.", ex);
			}
		}
	}
}
