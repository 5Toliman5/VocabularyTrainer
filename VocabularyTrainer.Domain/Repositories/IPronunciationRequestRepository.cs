using VocabularyTrainer.Domain.Models.Pronunciation;

namespace VocabularyTrainer.Domain.Repositories
{
	public interface IPronunciationRequestRepository
	{
		Task<PronunciationRequestLease?> ClaimAsync(CancellationToken cancellationToken);
		Task<bool> SetDesiredKeyAsync(PronunciationRequestLease lease, byte[] key, CancellationToken cancellationToken);
		Task<bool> FinishAsync(PronunciationRequestLease lease, byte status, string? errorCode, int? retrySeconds, CancellationToken cancellationToken);
		Task<bool> EnqueueAsync(int wordId, byte[] desiredKey, CancellationToken cancellationToken);
	}
}
