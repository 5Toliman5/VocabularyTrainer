using VocabularyTrainer.Domain.Models.Auth;

namespace VocabularyTrainer.Domain.Repositories
{
	public interface IVerificationCodeRepository
	{
		Task<int?> TryReserveAsync(NewVerificationCode code, TimeSpan cooldown, int hourlyLimit);

		Task DeleteAsync(int codeId);

		Task<int> DeleteExpiredBeforeAsync(DateTime threshold);

		Task<VerificationCodeInfo?> GetLatestAsync(string channel, string target, VerificationPurpose purpose);

		Task IncrementAttemptsAsync(int codeId, int maxAttempts);

		// Returns false if the code was already consumed (concurrent verification).
		Task<bool> ConsumeAsync(int codeId, int maxAttempts);
	}
}
