using System.Runtime.Versioning;
using Microsoft.Extensions.DependencyInjection;
using VocabularyTrainer.ApiClient;
using VocabularyTrainer.ApiClient.Auth;
using VocabularyTrainer.ApiClient.Pronunciation;
using VocabularyTrainer.Client.Local;
using VocabularyTrainer.Presentation;
using VocabularyTrainer.SampleData;
using VocabularyTrainer.Desktop.Session;
using VocabularyTrainer.Presentation.Settings;
using VocabularyTrainer.Ui;

namespace VocabularyTrainer.Desktop;

/// <summary>The only place that knows where the data lives. One scope serves one account.</summary>
public static class AppServices
{
	private const string ClientType = "Desktop";

	/// <summary>The application itself: every client talks to the server.</summary>
	public static ServiceProvider BuildForServer(Uri server, UiSettings settings, Action<IServiceCollection>? change = null)
	{
		var services = new ServiceCollection();
		services.AddSingleton(settings);
		AddTokenStore(services, server);
		services.AddApiClient(server.AbsoluteUri, ClientType);
		if (OperatingSystem.IsWindows())
		{
			services.AddPronunciationClient();
			services.AddScoped<IPronunciationAudio, WindowsPronunciationAudio>();
			services.AddScoped<PronunciationPlayer>();
		}
		services.AddScreens();
		change?.Invoke(services);
		return services.BuildServiceProvider();
	}

	/// <summary>The local mode: the server's services over the database in the folder, no network.</summary>
	public static ServiceProvider BuildLocal(string dataFolder, UiSettings settings, Action<IServiceCollection>? change = null)
	{
		var services = new ServiceCollection();
		services.AddSingleton(settings);
		services.AddLocalClient(dataFolder);
		services.AddScreens();
		change?.Invoke(services);
		return services.BuildServiceProvider();
	}

	/// <summary>Sample data in memory, for demonstrations, measuring runs and tests of the screens.</summary>
	public static ServiceProvider Build(FakeBackend backend, UiSettings settings, Action<IServiceCollection>? change = null)
	{
		var services = new ServiceCollection();
		services.AddSingleton(settings);
		services.AddSampleData(backend);
		services.AddScreens();
		change?.Invoke(services);
		return services.BuildServiceProvider();
	}

	private static void AddTokenStore(IServiceCollection services, Uri server)
	{
		if (OperatingSystem.IsWindows())
			AddProtectedTokenStore(services, server);
		else
			services.AddSingleton<ITokenStore, MemoryTokenStore>();
	}

	[SupportedOSPlatform("windows")]
	private static void AddProtectedTokenStore(IServiceCollection services, Uri server) =>
		services.AddScoped<ITokenStore>(sp => new DpapiTokenStore(DpapiTokenStore.PathFor(server), sp.GetRequiredService<IErrorLog>()));
}
