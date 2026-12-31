using Microsoft.EntityFrameworkCore;
using VocabularyTrainer.Domain.Entities;
using VocabularyTrainer.Domain.Models;
using VocabularyTrainer.Domain.Repositories;

namespace VocabularyTrainer.DataAccess.Repositories
{
	public class WordLeitnerParamsRepository(IVocabularyTrainerDbContext dbContext)
		: ScheduledParamsRepository<WordLeitnerParams>(dbContext), IWordLeitnerParamsRepository
	{
		protected override string AlgorithmCode => AlgorithmCodes.Leitner;

		protected override DbSet<WordLeitnerParams> States => DbContext.WordLeitnerParams;

		protected override Task<int> UpdateAsync(IQueryable<WordLeitnerParams> row, WordLeitnerParams @params)
		{
			return row.ExecuteUpdateAsync(s => s
				.SetProperty(p => p.Level, @params.Level)
				.SetProperty(p => p.NextDueAt, @params.NextDueAt));
		}
	}
}
