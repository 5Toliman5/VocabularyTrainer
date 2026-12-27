using VocabularyTrainer.Domain.Models.Pronunciation;

namespace VocabularyTrainer.Domain.Repositories
{
	public interface IPronunciationAssetRepository
	{
		Task<PronunciationAssetClaim> ClaimAsync(PronunciationAssetDescriptor asset, CancellationToken cancellationToken);
		Task<bool> CompleteAsync(byte[] cacheKey, Guid leaseToken, byte[] wavData, CancellationToken cancellationToken);
		Task<bool> FailAsync(byte[] cacheKey, Guid leaseToken, bool unavailable, CancellationToken cancellationToken);
		Task<PronunciationAssetClaimKind> GetStateAsync(PronunciationIdentity identity, CancellationToken cancellationToken);
		Task<bool> RetryFailedAsync(PronunciationIdentity identity, CancellationToken cancellationToken);
		Task<int> PurgeExpiredAsync(int batchSize, CancellationToken cancellationToken);
		Task<byte[]?> GetReadyAsync(PronunciationIdentity identity, CancellationToken cancellationToken);
	}
}
