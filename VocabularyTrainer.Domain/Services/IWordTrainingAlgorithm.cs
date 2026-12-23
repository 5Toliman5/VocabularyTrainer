using VocabularyTrainer.Domain.Models;

namespace VocabularyTrainer.Domain.Services
{
	// Strategy interface: each training algorithm implements its own scheduling
	// and review-handling logic with its own satellite parameter table.
	public interface IWordTrainingAlgorithm
	{
		AlgorithmInfo Info { get; }

		Task<List<int>> GetCandidateIdsAsync(int userId, int? dictionaryId, int limit, bool includeEarly = false, int afterWordId = 0);

		// Applies the user's grade to the card and persists updated parameters.
		Task ApplyReviewAsync(WordDto card, ReviewGrade grade);
	}
}
