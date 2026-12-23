using Common.Wrappers;
using VocabularyTrainer.Client.Core.Models;

namespace VocabularyTrainer.Client.Core.Services
{
	public interface ITrainingClient
	{
		Task<List<WordDto>> GetCandidatesAsync(DictionaryScope scope, int limit, bool includeEarly = false, int afterWordId = 0);
		Task<DateTime?> GetNextDueAtAsync(DictionaryScope scope);
		Task<Result> ApplyReviewAsync(ReviewWordRequest request);
		Task<IReadOnlyList<ReviewGrade>> GetSupportedGradesAsync(int dictionaryId);
	}
}
