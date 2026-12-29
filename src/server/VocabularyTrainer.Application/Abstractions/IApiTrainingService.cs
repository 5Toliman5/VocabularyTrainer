using Common.Wrappers;
using VocabularyTrainer.Domain.Models;

namespace VocabularyTrainer.Application.Abstractions
{
	public interface IApiTrainingService
	{
		Task<Result<List<WordDto>>> GetCandidatesAsync(int userId, DictionaryScope scope, int limit, bool includeEarly = false, int afterWordId = 0, DateTime? dayStartUtc = null, TargetKind target = TargetKind.Recognition);
		Task<Result<TrainingStatus>> GetStatusAsync(int userId, DictionaryScope scope, DateTime? dayStartUtc = null, TargetKind target = TargetKind.Recognition);
		Task<Result> UndoReviewAsync(int userId, Guid reviewId);
		Task<Result> ApplyReviewAsync(ReviewWordRequest request);
		Task<Result<IReadOnlyList<ReviewGrade>>> GetSupportedGradesAsync(int dictionaryId, int userId);
	}
}
