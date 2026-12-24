using VocabularyTrainer.Domain.Entities;

namespace VocabularyTrainer.Domain.Repositories
{
	public interface IWordSm2ParamsRepository
	{
		Task<List<int>> GetDueIdsAsync(int userId, int dictionaryId, int limit, DateTime dayStartUtc);
		Task<(int Due, int New)> GetQueueCountsAsync(int userId, int dictionaryId, DateTime dayStartUtc);
		Task DeleteAsync(int wordId);
		Task<List<int>> GetEarlyIdsAsync(int userId, int dictionaryId, int limit, int afterWordId);
		Task<DateTime?> GetNextDueAtAsync(int userId, int dictionaryId);
		Task<WordSm2Params?> GetAsync(int wordId);
		Task UpsertAsync(WordSm2Params @params);
	}
}
