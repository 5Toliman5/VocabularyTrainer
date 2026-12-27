using VocabularyTrainer.ApiClient.Auth;

namespace VocabularyTrainer.Desktop.Session;

/// <summary>Where there is no protected storage, the session ends with the program.</summary>
public sealed class MemoryTokenStore : ITokenStore
{
	private string? _token;

	public string? Load() => _token;
	public void Save(string refreshToken) => _token = refreshToken;
	public void Clear() => _token = null;
}
