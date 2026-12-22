using Common.Wrappers;
using VocabularyTrainer.Client.Core.Models;

namespace VocabularyTrainer.Client.Core.Services
{
	public interface ITrainingClient
	{
		Task<List<WordDto>> GetCandidatesAsync(DictionaryScope scope, int limit);
		Task<Result> ApplyReviewAsync(ReviewWordRequest request);
		Task<IReadOnlyList<ReviewGrade>> GetSupportedGradesAsync(int dictionaryId);
	}
}
