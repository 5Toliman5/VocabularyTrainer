using VocabularyTrainer.Domain.Models.Auth;

namespace VocabularyTrainer.Domain.Repositories
{
	public interface IRefreshTokenRepository
	{
		Task<RefreshTokenInfo?> GetByHashAsync(byte[] tokenHash);

		Task<int> AddAsync(NewRefreshToken token);

		Task<bool> IsActiveAsync(int userId, int sessionId);

		// Returns the replacement id or null if another request already revoked the token.
		Task<int?> RotateAsync(int oldTokenId, NewRefreshToken replacement);

		Task RevokeAsync(int tokenId);

		Task RevokeAllForUserAsync(int userId);

		Task<int> DeleteExpiredBeforeAsync(DateTime threshold);
	}
}
