using Microsoft.EntityFrameworkCore;
using VocabularyTrainer.Domain.Entities;
using VocabularyTrainer.Domain.Models;
using VocabularyTrainer.Domain.Repositories;

namespace VocabularyTrainer.DataAccess.Repositories
{
	public class WordFsrsParamsRepository(IVocabularyTrainerDbContext dbContext)
		: ScheduledParamsRepository<WordFsrsParams>(dbContext), IWordFsrsParamsRepository
	{
		protected override string AlgorithmCode => AlgorithmCodes.Fsrs;

		protected override DbSet<WordFsrsParams> States => DbContext.WordFsrsParams;

		protected override Task<int> UpdateAsync(IQueryable<WordFsrsParams> row, WordFsrsParams @params)
		{
			return row.ExecuteUpdateAsync(s => s
				.SetProperty(p => p.Stability, @params.Stability)
				.SetProperty(p => p.Difficulty, @params.Difficulty)
				.SetProperty(p => p.Lapses, @params.Lapses)
				.SetProperty(p => p.LastReviewedAt, @params.LastReviewedAt)
				.SetProperty(p => p.NextDueAt, @params.NextDueAt));
		}
	}
}
