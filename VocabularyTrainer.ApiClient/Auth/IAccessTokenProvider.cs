namespace VocabularyTrainer.ApiClient.Auth
{
	internal interface IAccessTokenProvider
	{
		// Null when there is no signed-in session.
		Task<string?> GetAccessTokenAsync(CancellationToken cancellationToken);

		// Replaces a rejected or expiring token. Null when the session cannot be renewed.
		Task<string?> RefreshAccessTokenAsync(string? rejectedToken, CancellationToken cancellationToken);

		Task InvalidateAsync(string rejectedToken);
	}
}
