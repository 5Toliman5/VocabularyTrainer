using VocabularyTrainer.Domain.Models;

namespace VocabularyTrainer.Domain.Repositories
{
	public interface ITrainingReviewRepository
	{
		// Runs under a per-word lock only for a new review. False rolls back both state and history.
		Task ApplyOnceAsync(ReviewWordRequest request, Func<string, Task<bool>> tryApplyAlgorithm);
	}
}
