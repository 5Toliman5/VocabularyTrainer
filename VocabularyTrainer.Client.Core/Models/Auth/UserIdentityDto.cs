namespace VocabularyTrainer.Client.Core.Models.Auth
{
	public record UserIdentityDto
	(
		int Id,
		string Provider,
		string ProviderKey,
		DateTime CreatedAt,
		DateTime? LastLoginAt
	);
}
