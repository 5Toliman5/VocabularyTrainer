using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;
using Testcontainers.MsSql;
using VocabularyTrainer.IntegrationTests.Support;

[assembly: AssemblyFixture(typeof(SqlServerFixture))]

namespace VocabularyTrainer.IntegrationTests.Support
{
	// One SQL Server container for the whole run; every test class gets its own database inside it.
	public sealed class SqlServerFixture : IAsyncDisposable
	{
		private const string Image = "mcr.microsoft.com/mssql/server:2022-latest";

		private static readonly string[] SchemaScripts =
		[
			"Users", "Algorithms", "Dictionaries", "Words", "WordTranslations", "WordWeightBasedParams",
			"WordFsrsParams", "WordLeitnerParams", "TrainingReviews", "UserIdentities", "RefreshTokens", "VerificationCodes",
			"PronunciationAssets", "PronunciationRequests", "ReminderSettings",
		];

		private static readonly string[] MigrationScripts = ["015_deck_translation_language.sql"];

		// Started on first use, so tests that need no database still run on a machine without Docker.
		private readonly Lazy<Task<MsSqlContainer>> _container = new(StartAsync);

		public async ValueTask DisposeAsync()
		{
			if (_container.IsValueCreated && _container.Value.IsCompletedSuccessfully)
			{
				await _container.Value.Result.DisposeAsync();
			}
		}

		private static async Task<MsSqlContainer> StartAsync()
		{
			var container = new MsSqlBuilder(Image).Build();
			await container.StartAsync();

			return container;
		}

		public async Task<string> CreateEmptyDatabaseAsync()
		{
			var server = (await _container.Value).GetConnectionString();
			var name = $"test_{Guid.NewGuid():N}";
			await ExecuteAsync(server, $"CREATE DATABASE [{name}]");

			return new SqlConnectionStringBuilder(server) { InitialCatalog = name }.ConnectionString;
		}

		public async Task<string> CreateDatabaseAsync()
		{
			var connectionString = await CreateEmptyDatabaseAsync();

			foreach (var table in SchemaScripts)
			{
				await RunScriptAsync(connectionString, $"{table}.sql");
			}

			foreach (var migration in MigrationScripts)
			{
				await RunScriptAsync(connectionString, Path.Combine("Migrations", migration));
			}

			return connectionString;
		}

		public static async Task RunScriptAsync(string connectionString, string relativePath)
		{
			var script = await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "Database", relativePath));
			var batches = Regex.Split(script, @"^\s*GO\s*$", RegexOptions.Multiline | RegexOptions.IgnoreCase);

			await using var connection = new SqlConnection(connectionString);
			await connection.OpenAsync();

			foreach (var batch in batches.Where(batch => !string.IsNullOrWhiteSpace(batch)))
			{
				await using var command = new SqlCommand(batch, connection);
				await command.ExecuteNonQueryAsync();
			}
		}

		public static async Task ExecuteAsync(string connectionString, string sql)
		{
			await using var connection = new SqlConnection(connectionString);
			await connection.OpenAsync();
			await using var command = new SqlCommand(sql, connection);
			await command.ExecuteNonQueryAsync();
		}

		public static async Task<T> ScalarAsync<T>(string connectionString, string sql)
		{
			await using var connection = new SqlConnection(connectionString);
			await connection.OpenAsync();
			await using var command = new SqlCommand(sql, connection);

			return (T)await command.ExecuteScalarAsync();
		}
	}
}
