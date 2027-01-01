using VocabularyTrainer.Domain.Entities;
using VocabularyTrainer.Domain.Models;

namespace VocabularyTrainer.Domain.Repositories
{
	// The state and queue of an algorithm that puts cards off until a due date.
	public interface IScheduledParamsRepository<TParams> where TParams : class, IScheduledCardState
	{
		Task<List<int>> GetDueIdsAsync(int userId, int deckId, int limit, DateTime dayStartUtc, TargetKind target);
		Task<(int Due, int New)> GetQueueCountsAsync(int userId, int deckId, DateTime dayStartUtc, TargetKind target);
		Task<List<int>> GetEarlyIdsAsync(int userId, int deckId, int limit, int afterWordId, TargetKind target);
		Task<DateTime?> GetNextDueAtAsync(int userId, int deckId, TargetKind target);
		Task<List<DateTime>> GetDueDatesAsync(int userId, int deckId, DateTime untilUtc, TargetKind target);
		Task<TParams?> GetAsync(int wordId, TargetKind target);
		Task UpsertAsync(TParams @params);
		Task DeleteAsync(int wordId, TargetKind target);
	}
}
