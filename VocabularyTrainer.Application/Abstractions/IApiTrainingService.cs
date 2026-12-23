using Common.Wrappers;
using VocabularyTrainer.Domain.Models;

namespace VocabularyTrainer.Application.Abstractions
{
	public interface IApiTrainingService
	{
		Task<Result<List<WordDto>>> GetCandidatesAsync(int userId, DictionaryScope scope, int limit, bool includeEarly = false, int afterWordId = 0);
		Task<Result<DateTime?>> GetNextDueAtAsync(int userId, DictionaryScope scope);
		Task<Result> ApplyReviewAsync(ReviewWordRequest request);
		Task<Result<IReadOnlyList<ReviewGrade>>> GetSupportedGradesAsync(int dictionaryId, int userId);
	}
}
