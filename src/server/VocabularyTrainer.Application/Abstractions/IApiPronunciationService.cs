using Common.Wrappers;

namespace VocabularyTrainer.Application.Abstractions
{
	public interface IApiPronunciationService
	{
		Task<Result<byte[]>> GetAsync(int wordId, int userId, CancellationToken cancellationToken);
	}
}
