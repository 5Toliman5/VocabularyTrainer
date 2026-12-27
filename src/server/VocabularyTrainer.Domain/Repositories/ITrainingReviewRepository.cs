using VocabularyTrainer.Domain.Models;

namespace VocabularyTrainer.Domain.Repositories
{
	public interface ITrainingReviewRepository
	{
		// Runs under a per-word lock only for a new review. False rolls back both state and history.
		// The callback returns the state before the review, or null to roll back.
		Task ApplyOnceAsync(ReviewWordRequest request, Func<string, Task<string>> tryApplyAlgorithm);

		// Only the latest review of a word can be undone. The callback gets the algorithm code, word id and stored state.
		Task<UndoOutcome> UndoAsync(int userId, Guid reviewId, Func<string, int, string, Task> restore);

		Task<int> CountSinceAsync(int userId, int? dictionaryId, DateTime sinceUtc);
	}
}
