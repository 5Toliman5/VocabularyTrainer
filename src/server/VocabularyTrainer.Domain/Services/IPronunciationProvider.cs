using Common.Wrappers;

namespace VocabularyTrainer.Domain.Services
{
	public interface IPronunciationProvider
	{
		Task<Result<byte[]>> SynthesizeAsync(int userId, string text, string locale, string voice, CancellationToken cancellationToken);
	}
}
