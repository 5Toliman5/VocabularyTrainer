namespace VocabularyTrainer.Domain.Models.Pronunciation
{
	public sealed record PronunciationAssetDescriptor(
		PronunciationIdentity Identity,
		string Locale,
		string Engine,
		string Voice,
		string ModelVersion,
		string OutputProfile
	);

	public enum PronunciationAssetClaimKind
	{
		Claimed,
		Ready,
		Busy,
		Failed,
		Unavailable,
		Missing,
	}

	public sealed record PronunciationAssetClaim(PronunciationAssetClaimKind Kind, Guid? LeaseToken = null, byte[]? Audio = null, int? RetryAfterSeconds = null);
}
