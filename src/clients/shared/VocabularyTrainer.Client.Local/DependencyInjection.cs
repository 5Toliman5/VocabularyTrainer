using Microsoft.Extensions.DependencyInjection;
using VocabularyTrainer.Application;
using VocabularyTrainer.Client.Core.Services;
using VocabularyTrainer.Client.Local.Clients;
using VocabularyTrainer.Client.Local.Data;
using VocabularyTrainer.DataAccess.Sqlite;

namespace VocabularyTrainer.Client.Local
{
	public static class DependencyInjection
	{
		public static string DefaultDataFolder { get; } =
			Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "VocabularyTrainer");

		// The counterpart of AddApiClient. The database is prepared by the first call that needs it;
		// hosts call IAccountClient.TryRestoreSessionAsync at start to see its errors there.
		public static IServiceCollection AddLocalClient(this IServiceCollection services, string dataFolder)
		{
			var file = new LocalDatabaseFile(Path.GetFullPath(dataFolder), new SqliteSchema());

			services.AddApplicationCore();
			services.AddSqliteDataAccess(file.DatabasePath);

			services.AddSingleton(provider => new LocalSession(provider.GetRequiredService<IServiceScopeFactory>(), file));
			services.AddSingleton<ILocalData>(provider => provider.GetRequiredService<LocalSession>());

			services.AddScoped<IAccountClient, LocalAccountClient>();
			services.AddScoped<IWordsClient, LocalWordsClient>();
			services.AddScoped<IDictionariesClient, LocalDictionariesClient>();
			services.AddScoped<ITrainingClient, LocalTrainingClient>();
			services.AddScoped<IAlgorithmCatalog, LocalAlgorithmCatalog>();
			services.AddScoped<IRemindersClient, LocalRemindersClient>();
			services.AddScoped<IWordTrainerService, WordTrainerService>();

			return services;
		}
	}
}
