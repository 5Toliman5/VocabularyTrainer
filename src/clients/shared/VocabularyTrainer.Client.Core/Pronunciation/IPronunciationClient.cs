using Common.Wrappers;

namespace VocabularyTrainer.Client.Core.Pronunciation
{
	public interface IPronunciationClient
	{
		Task<Result<byte[]>> GetAsync(int wordId, CancellationToken cancellationToken = default);
	}
}
