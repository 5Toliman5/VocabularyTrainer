using VocabularyTrainer.SharedScenarios;

namespace VocabularyTrainer.LocalTests;

public sealed class LocalClientScenarios : ClientScenarios, IAsyncDisposable
{
	private readonly LocalFolder _folder = new();

	protected override Task<Clients> NewUserAsync() => _folder.OpenAsync();

	public ValueTask DisposeAsync() => _folder.DisposeAsync();
}
