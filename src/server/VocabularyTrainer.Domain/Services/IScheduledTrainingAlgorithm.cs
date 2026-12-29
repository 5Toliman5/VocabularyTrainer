using VocabularyTrainer.Domain.Models;

namespace VocabularyTrainer.Domain.Services
{
	// Algorithms that put cards off until a due date, so the cards can also be practised ahead of it.
	public interface IScheduledTrainingAlgorithm : IWordTrainingAlgorithm
	{
		// Pages through every card by id, due or not.
		Task<List<int>> GetEarlyCandidateIdsAsync(int userId, int dictionaryId, int limit, int afterWordId, TargetKind target);

		Task<DateTime?> GetNextDueAtAsync(int userId, int dictionaryId, TargetKind target);

		// Cards already due, and new cards still allowed today.
		Task<(int Due, int New)> GetQueueCountsAsync(int userId, int dictionaryId, DateTime dayStartUtc, TargetKind target);
	}
}
