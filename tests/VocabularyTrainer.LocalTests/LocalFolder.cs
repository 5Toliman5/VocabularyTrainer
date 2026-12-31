using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using VocabularyTrainer.Client.Core.Services;
using VocabularyTrainer.Client.Local;
using VocabularyTrainer.SharedScenarios;

namespace VocabularyTrainer.LocalTests;

// A data folder with any number of local clients over it, each as a host would build it.
public sealed class LocalFolder : IAsyncDisposable
{
	private readonly List<ServiceProvider> _hosts = [];

	public string Path { get; } = Directory.CreateTempSubdirectory("vocabulary-").FullName;

	public string DatabasePath => System.IO.Path.Combine(Path, "vocabulary.db");

	public ServiceProvider NewHost()
	{
		var host = new ServiceCollection()
			.AddLocalClient(Path)
			.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
		_hosts.Add(host);

		return host;
	}

	// The clients of one host, opened the way an application opens them at start.
	public async Task<Clients> OpenAsync(ServiceProvider? host = null)
	{
		var scope = (host ?? NewHost()).CreateAsyncScope();
		var provider = scope.ServiceProvider;
		await provider.GetRequiredService<IAccountClient>().TryRestoreSessionAsync();

		return new Clients(
			provider.GetRequiredService<IDictionariesClient>(),
			provider.GetRequiredService<IWordsClient>(),
			provider.GetRequiredService<ITrainingClient>(),
			provider.GetRequiredService<IAlgorithmCatalog>(),
			provider.GetRequiredService<IRemindersClient>());
	}

	public async Task CloseAsync()
	{
		foreach (var host in _hosts) await host.DisposeAsync();

		_hosts.Clear();
		SqliteConnection.ClearAllPools();
	}

	public async ValueTask DisposeAsync()
	{
		await CloseAsync();

		try
		{
			Directory.Delete(Path, recursive: true);
		}
		catch (IOException)
		{
			// A test running beside this one may still hold the pool; the folder is in the temp directory.
		}
	}
}
