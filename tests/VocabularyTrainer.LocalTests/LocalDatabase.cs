using Common.Wrappers;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using VocabularyTrainer.Application;
using VocabularyTrainer.Application.Abstractions;
using VocabularyTrainer.Application.Services.Algorithms;
using VocabularyTrainer.DataAccess;
using VocabularyTrainer.DataAccess.Sqlite;
using VocabularyTrainer.Domain.Models;
using VocabularyTrainer.Domain.Repositories;

namespace VocabularyTrainer.LocalTests;

// A database file of its own with the real services and repositories over it, the way the local mode wires them.
public sealed class LocalDatabase : IAsyncDisposable
{
	private readonly string _folder;
	private readonly ServiceProvider _services;

	private LocalDatabase(string folder)
	{
		_folder = folder;
		_services = new ServiceCollection()
			.AddApplicationCore()
			.AddSqliteDataAccess(Path.Combine(folder, "vocabulary.db"))
			.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
	}

	public int UserId { get; private set; }

	public static async Task<LocalDatabase> CreateAsync()
	{
		var database = new LocalDatabase(Directory.CreateTempSubdirectory("vocabulary-").FullName);

		await database.Run<VocabularyTrainerDbContext>(context => context.Database.MigrateAsync());
		await database.Run<AlgorithmsSeeder>(seeder => seeder.SeedAsync());
		database.UserId = await database.Run<IUserRepository, int>(users =>
			users.CreateWithIdentityAsync("Tester", null, "local", "local"));

		return database;
	}

	// A scope per call, as the local client will do.
	public async Task<TResult> Run<TService, TResult>(Func<TService, Task<TResult>> action)
	{
		await using var scope = _services.CreateAsyncScope();

		return await action(scope.ServiceProvider.GetRequiredService<TService>());
	}

	public async Task Run<TService>(Func<TService, Task> action)
	{
		await using var scope = _services.CreateAsyncScope();
		await action(scope.ServiceProvider.GetRequiredService<TService>());
	}

	public Task<Result<DictionaryDto>> AddDictionaryAsync(string name, string algorithm = AlgorithmCodes.WeightBased) =>
		Run<IApiDictionaryService, Result<DictionaryDto>>(service =>
			service.AddAsync(new AddDictionaryRequest(UserId, name, "en", algorithm)));

	public async Task<int> NewDictionaryAsync(string name = "English", string algorithm = AlgorithmCodes.WeightBased) =>
		(await AddDictionaryAsync(name, algorithm)).Value.Id;

	public Task<Result<int>> AddWordAsync(int dictionaryId, string value, string translation = "translation") =>
		Run<IApiWordService, Result<int>>(service =>
			service.AddAsync(new AddWordRequest(value, [new WordTranslationDto(translation)], UserId, dictionaryId)));

	public async Task<WordDto> WordAsync(int wordId) =>
		(await Run<IApiWordService, WordDto>(service => service.GetByIdAsync(wordId, UserId)))!;

	public ValueTask DisposeAsync()
	{
		var disposed = _services.DisposeAsync();
		SqliteConnection.ClearAllPools();

		try
		{
			Directory.Delete(_folder, recursive: true);
		}
		catch (IOException)
		{
			// A test running beside this one may still hold the pool; the folder is in the temp directory.
		}

		return disposed;
	}
}
