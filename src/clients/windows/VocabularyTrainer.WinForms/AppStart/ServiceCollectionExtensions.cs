using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Serilog;
using VocabularyTrainer.Client.Local;

namespace VocabularyTrainer.WinForms.AppStart
{
	public static class ServiceCollectionExtensions
	{
		public static IServiceCollection AddVocabularyTrainerServices(this IServiceCollection services, string dataFolder)
		{
			ConfigureLogging(services, Path.Combine(dataFolder, "logs"));

			services.AddLocalClient(dataFolder);
			services.AddScoped<IStartupPrompt, StartupPrompt>();
			services.AddScoped<LocalStartup>();

			return services;
		}

		private static void ConfigureLogging(IServiceCollection services, string logsPath)
		{
			try
			{
				Directory.CreateDirectory(logsPath);
				Log.Logger = new LoggerConfiguration()
					.MinimumLevel.Information()
					.WriteTo.File(
						path: Path.Combine(logsPath, "log-.txt"),
						rollingInterval: RollingInterval.Day,
						outputTemplate: "{Timestamp:yyyy-MM-dd HH:mm:ss.fff} [{Level:u3}] {SourceContext} {Message:lj}{NewLine}{Exception}")
					.CreateLogger();
			}
			catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
			{
				// The database startup must still be able to report its error and offer recovery.
				Log.Logger = new LoggerConfiguration().CreateLogger();
			}

			services.AddLogging(builder =>
			{
				builder.ClearProviders();
				builder.AddSerilog(dispose: true);
			});
		}
	}
}
