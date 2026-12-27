using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Serilog;
using VocabularyTrainer.ApiClient;
using VocabularyTrainer.ApiClient.Auth;
using VocabularyTrainer.WinForms.Shared;

namespace VocabularyTrainer.WinForms.AppStart
{
	public static class ServiceCollectionExtensions
	{
		public static IServiceCollection AddVocabularyTrainerServices(
			this IServiceCollection services, AppConfig config)
		{
			ConfigureLogging(services, config.LogsDirectory);

			services.AddServerBackend(config);

			return services;
		}

		private static void AddServerBackend(this IServiceCollection services, AppConfig config)
		{
			services.AddScoped<ITokenStore, DpapiTokenStore>();
			services.AddApiClient(config.ApiBaseUrl, Constants.ClientType);
			services.AddScoped<IStartupSignIn, ServerSignIn>();
		}

		private static void ConfigureLogging(IServiceCollection services, string logsDirectory)
		{
			var logsPath = Path.IsPathRooted(logsDirectory)
				? logsDirectory
				: Path.Combine(AppContext.BaseDirectory, logsDirectory);

			Directory.CreateDirectory(logsPath);

			Log.Logger = new LoggerConfiguration()
				.MinimumLevel.Information()
				.WriteTo.File(
					path: Path.Combine(logsPath, "log-.txt"),
					rollingInterval: RollingInterval.Day,
					outputTemplate: "{Timestamp:yyyy-MM-dd HH:mm:ss.fff} [{Level:u3}] {SourceContext} {Message:lj}{NewLine}{Exception}")
				.CreateLogger();

			services.AddLogging(builder =>
			{
				builder.ClearProviders();
				builder.AddSerilog(dispose: true);
			});
		}
	}
}
