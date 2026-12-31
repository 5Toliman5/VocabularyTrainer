using System.Security.Cryptography;
using Microsoft.Extensions.DependencyInjection;
using VocabularyTrainer.DataAccess;
using VocabularyTrainer.DataAccess.SqlServer;
using VocabularyTrainer.Domain.Models;
using VocabularyTrainer.Domain.Models.Auth;
using VocabularyTrainer.Domain.Repositories;

namespace VocabularyTrainer.IntegrationTests.Support
{
	public sealed class DatabaseFixture(SqlServerFixture server) : IAsyncLifetime
	{
		private ServiceProvider _services;

		public string ConnectionString { get; private set; }

		public async ValueTask InitializeAsync()
		{
			ConnectionString = await server.CreateDatabaseAsync();
			_services = BuildServices(ConnectionString);

			await Run<IAlgorithmRepository>(repository => repository.EnsureExistsAsync(AlgorithmCodes.WeightBased));
			await Run<IAlgorithmRepository>(repository => repository.EnsureExistsAsync(AlgorithmCodes.Fsrs));
			await Run<IAlgorithmRepository>(repository => repository.EnsureExistsAsync(AlgorithmCodes.Leitner));
		}

		public async ValueTask DisposeAsync()
		{
			if (_services is not null) await _services.DisposeAsync();
		}

		public static ServiceProvider BuildServices(string connectionString) =>
			new ServiceCollection().AddSqlServerDataAccess(connectionString).BuildServiceProvider(validateScopes: true);

		// A scope per call, like one HTTP request, so tracked entities never leak between steps.
		public async Task<TResult> Run<TRepository, TResult>(Func<TRepository, Task<TResult>> action)
		{
			await using var scope = _services.CreateAsyncScope();
			return await action(scope.ServiceProvider.GetRequiredService<TRepository>());
		}

		public async Task Run<TRepository>(Func<TRepository, Task> action)
		{
			await using var scope = _services.CreateAsyncScope();
			await action(scope.ServiceProvider.GetRequiredService<TRepository>());
		}

		public static byte[] NewHash() => RandomNumberGenerator.GetBytes(32);

		public static string NewEmail() => $"{Guid.NewGuid():N}@example.com";

		public Task<int> CreateUserAsync(string email = null) =>
			Run<IUserRepository, int>(users =>
				users.CreateWithIdentityAsync("Tester", "hash", IdentityProviders.Email, email ?? NewEmail()));

		public async Task<int> CreateDictionaryAsync(
			int userId, string name = null, string language = "en", string algorithm = AlgorithmCodes.WeightBased)
		{
			var algorithmId = await AlgorithmIdAsync(algorithm);
			var request = new AddDictionaryRequest(userId, name ?? Guid.NewGuid().ToString("N"), language, algorithm);

			return await Run<IDictionaryRepository, int>(dictionaries => dictionaries.AddAsync(request, algorithmId));
		}

		public async Task<int> AlgorithmIdAsync(string code) =>
			(await Run<IAlgorithmRepository, int?>(algorithms => algorithms.GetIdByCodeAsync(code))).Value;

		public Task<int> CreateWordAsync(int userId, int dictionaryId, string value, string translation = "translation")
		{
			var request = new AddWordRequest(value, [new WordTranslationDto(translation)], userId, dictionaryId);

			return Run<IWordRepository, int>(words => words.AddAsync(request, value.ToLowerInvariant()));
		}
	}
}
