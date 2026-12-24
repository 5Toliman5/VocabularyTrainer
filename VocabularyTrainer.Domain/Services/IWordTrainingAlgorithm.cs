using VocabularyTrainer.Domain.Models;

namespace VocabularyTrainer.Domain.Services
{
	// Strategy interface: each training algorithm implements its own scheduling
	// and review-handling logic with its own satellite parameter table.
	public interface IWordTrainingAlgorithm
	{
		AlgorithmInfo Info { get; }

		// dayStartUtc is the start of the user's current day, for daily limits.
		Task<List<int>> GetCandidateIdsAsync(int userId, int dictionaryId, int limit, DateTime dayStartUtc);

		// Applies the user's grade to the card and persists updated parameters.
		Task ApplyReviewAsync(WordDto card, ReviewGrade grade);

		// A snapshot of the card's parameters that RestoreStateAsync accepts.
		Task<string> CaptureStateAsync(int wordId);

		Task RestoreStateAsync(int wordId, string state);
	}
}
