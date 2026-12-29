using VocabularyTrainer.Domain.Models;

namespace VocabularyTrainer.Domain.Services
{
	// Strategy interface: each training algorithm implements its own scheduling
	// and review-handling logic with its own satellite parameter table.
	public interface IWordTrainingAlgorithm
	{
		AlgorithmInfo Info { get; }

		// dayStartUtc is the start of the user's current day, for daily limits.
		Task<List<int>> GetCandidateIdsAsync(int userId, int dictionaryId, int limit, DateTime dayStartUtc, TargetKind target);

		// Applies the user's grade to the card and persists updated parameters.
		Task ApplyReviewAsync(int wordId, ReviewGrade grade, TargetKind target);

		// A snapshot of the card's parameters that RestoreStateAsync accepts.
		Task<string> CaptureStateAsync(int wordId, TargetKind target);

		Task RestoreStateAsync(int wordId, string state, TargetKind target);
	}
}
