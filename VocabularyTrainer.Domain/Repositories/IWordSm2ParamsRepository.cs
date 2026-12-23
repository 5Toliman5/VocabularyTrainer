using VocabularyTrainer.Domain.Entities;

namespace VocabularyTrainer.Domain.Repositories
{
	public interface IWordSm2ParamsRepository
	{
		Task<List<int>> GetCandidateIdsAsync(int userId, int? dictionaryId, int limit, bool includeEarly = false, int afterWordId = 0);
		Task<DateTime?> GetNextDueAtAsync(int userId, int dictionaryId);
		Task<WordSm2Params?> GetAsync(int wordId);
		Task UpsertAsync(WordSm2Params @params);
	}
}
