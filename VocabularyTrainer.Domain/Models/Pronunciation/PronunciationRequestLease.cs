namespace VocabularyTrainer.Domain.Models.Pronunciation
{
	public sealed record PronunciationRequestLease(int WordId, int UserId, long Revision, Guid LeaseToken);
}
