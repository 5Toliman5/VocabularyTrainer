using Microsoft.Extensions.DependencyInjection;
using VocabularyTrainer.ApiClient.Auth;
using VocabularyTrainer.Client.Core.Services;
using VocabularyTrainer.Desktop.Fakes;
using VocabularyTrainer.Desktop.Presentation;
using VocabularyTrainer.Desktop.Settings;
using VocabularyTrainer.Desktop.Views;

namespace VocabularyTrainer.Desktop;

/// <summary>The only place that knows there is no server. A session is one scope.</summary>
public static class AppServices
{
	public static ServiceProvider Build(FakeBackend backend, UiSettings settings, Action<IServiceCollection>? change = null)
	{
		var services = new ServiceCollection();
		services.AddSingleton(settings);
		AddFakeClient(services, backend);
		AddScreens(services);
		change?.Invoke(services);
		return services.BuildServiceProvider();
	}

	// With the server this becomes AddApiClient and a token store.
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
