using VocabularyTrainer.ApiClient;
using Microsoft.Extensions.DependencyInjection;
using VocabularyTrainer.Client.Core.Services;
using VocabularyTrainer.Presentation;

namespace VocabularyTrainer.SampleData;

public static class SampleDataServices
{
	/// <summary>The data clients, answering from memory instead of the server.</summary>
	public static void AddSampleData(this IServiceCollection services, FakeBackend backend)
	{
		services.AddSingleton<IClientFailures, HttpClientFailures>();
		services.AddSingleton(backend);
		services.AddSingleton<FakeAccount>();
		services.AddSingleton<IAccountClient>(sp => sp.GetRequiredService<FakeAccount>());
		services.AddSingleton<IAccountSettingsClient>(sp => sp.GetRequiredService<FakeAccount>());
		services.AddSingleton<IDemoHint>(sp => sp.GetRequiredService<FakeAccount>());
		services.AddScoped<IWordsClient, FakeWordsClient>();
		services.AddScoped<IDecksClient, FakeDecksClient>();
		services.AddScoped<ITrainingClient, FakeTrainingClient>();
		services.AddScoped<IAlgorithmCatalog, FakeAlgorithmCatalog>();
		services.AddScoped<IRemindersClient, FakeRemindersClient>();
		services.AddScoped<IWordTrainerService, WordTrainerService>();
	}
}
