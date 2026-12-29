using VocabularyTrainer.Domain.Entities;

namespace VocabularyTrainer.Domain.Repositories
{
	// A word with no FSRS state but an SM-2 schedule is due when SM-2 says, not new.
	public interface IWordFsrsParamsRepository
	{
		Task<List<int>> GetDueIdsAsync(int userId, int dictionaryId, int limit, DateTime dayStartUtc);
		Task<(int Due, int New)> GetQueueCountsAsync(int userId, int dictionaryId, DateTime dayStartUtc);
		Task<List<int>> GetEarlyIdsAsync(int userId, int dictionaryId, int limit, int afterWordId);
		Task<DateTime?> GetNextDueAtAsync(int userId, int dictionaryId);
		Task<WordFsrsParams?> GetAsync(int wordId);
		Task UpsertAsync(WordFsrsParams @params);
		Task DeleteAsync(int wordId);
	}
}
