using VocabularyTrainer.Domain.Models;
using VocabularyTrainer.Domain.Entities;

namespace VocabularyTrainer.Domain.Repositories
{
	public interface IWordWeightBasedParamsRepository
	{
		Task<List<(int WordId, int? Weight)>> GetCandidatePoolAsync(int userId, int? dictionaryId, TargetKind target);
		Task<WordWeightBasedParams?> GetAsync(int wordId, TargetKind target);
		Task UpsertAsync(int wordId, int weight, TargetKind target);
		Task DeleteAsync(int wordId, TargetKind target);
	}
}
