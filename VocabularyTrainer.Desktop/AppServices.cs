using System.Runtime.Versioning;
using Microsoft.Extensions.DependencyInjection;
using VocabularyTrainer.ApiClient;
using VocabularyTrainer.ApiClient.Auth;
using VocabularyTrainer.Client.Core.Services;
using VocabularyTrainer.Desktop.Fakes;
using VocabularyTrainer.Desktop.Presentation;
using VocabularyTrainer.Desktop.Session;
using VocabularyTrainer.Desktop.Settings;
using VocabularyTrainer.Desktop.Views;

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
		AddScreens(services);
		change?.Invoke(services);
		return services.BuildServiceProvider();
	}

	/// <summary>Sample data in memory, for demonstrations, measuring runs and tests of the screens.</summary>
	public static ServiceProvider Build(FakeBackend backend, UiSettings settings, Action<IServiceCollection>? change = null)
	{
		var services = new ServiceCollection();
		services.AddSingleton(settings);
		AddFakeClient(services, backend);
		AddScreens(services);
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
		services.AddScoped<ITokenStore>(_ => new DpapiTokenStore(DpapiTokenStore.PathFor(server)));

	private static void AddFakeClient(IServiceCollection services, FakeBackend backend)
	{
		services.AddSingleton(backend);
		services.AddSingleton<FakeAccount>();
		services.AddSingleton<IAccountClient>(sp => sp.GetRequiredService<FakeAccount>());
		services.AddSingleton<IAccountSettingsClient>(sp => sp.GetRequiredService<FakeAccount>());
		services.AddSingleton<IDemoHint>(sp => sp.GetRequiredService<FakeAccount>());
		services.AddScoped<IWordsClient, FakeWordsClient>();
		services.AddScoped<IDictionariesClient, FakeDictionariesClient>();
		services.AddScoped<ITrainingClient, FakeTrainingClient>();
		services.AddScoped<IAlgorithmCatalog, FakeAlgorithmCatalog>();
		services.AddScoped<IWordTrainerService, WordTrainerService>();
	}

	private static void AddScreens(IServiceCollection services)
	{
		services.AddScoped<DialogHost>();
		services.AddScoped<IDialogs>(sp => sp.GetRequiredService<DialogHost>());
		services.AddScoped<ShellViewModel>();
		services.AddScoped<INavigation>(sp => sp.GetRequiredService<ShellViewModel>());
		services.AddScoped<ActionRunner>();
		services.AddScoped<DeckCatalog>();
		services.AddScoped<TrainingViewModel>(sp => ActivatorUtilities.CreateInstance<TrainingViewModel>(sp));
		services.AddScoped<DecksViewModel>();
		services.AddScoped<WordsViewModel>();
		services.AddScoped<AccountViewModel>();
	}
}
