namespace VocabularyTrainer.ApiClient.Auth
{
	// Persists the refresh token between app launches. The host decides how (DPAPI on Windows, Keychain on macOS, ...).
	public interface ITokenStore
	{
		// Shared stores should serialize the entire read/rotate/write operation across processes.
		ValueTask<IDisposable?> AcquireAsync(CancellationToken cancellationToken) => ValueTask.FromResult<IDisposable?>(null);

		string? Load();

		void Save(string refreshToken);

		void Clear();
	}
}
