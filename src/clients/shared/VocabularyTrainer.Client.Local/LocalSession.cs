using System.Data.Common;
using Common;
using Common.Wrappers;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using VocabularyTrainer.Application.Services.Algorithms;
using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.Client.Core.Services;
using VocabularyTrainer.Client.Local.Data;
using VocabularyTrainer.Domain.Exceptions;
using VocabularyTrainer.Domain.Repositories;

namespace VocabularyTrainer.Client.Local
{
	// The one way from the clients to the server services: a ready database, the local user,
	// a DI scope per call, and nothing on the caller's thread.
	internal sealed class LocalSession(IServiceScopeFactory scopes, LocalDatabaseFile file) : ILocalData, IDisposable
	{
		private const int MaxCalls = 16;
		private const string Identity = "local";

		// A call takes one place; preparing and restoring take all of them.
		private readonly SemaphoreSlim _calls = new(MaxCalls, MaxCalls);
		private readonly SemaphoreSlim _exclusive = new(1, 1);
		private volatile UserModel? _user;

		public string DatabasePath => file.DatabasePath;

		public UserModel? User => _user;

		public Task<UserModel> ReadyAsync() => Task.Run(PrepareOnceAsync);

		public async Task<TResult> RunAsync<TService, TResult>(Func<TService, int, Task<TResult>> action)
			where TService : notnull
		{
			await ReadyAsync();

			return await Task.Run(async () =>
			{
				await _calls.WaitAsync();

				try
				{
					var user = _user ?? throw new LocalDataException(LocalDataError.Failed);

					await using var scope = scopes.CreateAsyncScope();

					return await action(scope.ServiceProvider.GetRequiredService<TService>(), user.Id);
				}
				catch (Exception ex) when (ex is DatabaseException or DbException or DbUpdateException)
				{
					throw Describe(ex);
				}
				finally
				{
					_calls.Release();
				}
			});
		}

		public Task BackupAsync(string targetPath) => Task.Run(async () =>
		{
			await PrepareOnceAsync();
			Guard(() => file.Backup(targetPath));
		});

		public Task RestoreAsync(string sourcePath) => Task.Run(() => AloneAsync(async () =>
		{
			// A restore that fails leaves the database and therefore the user as they were.
			await file.RestoreAsync(sourcePath);

			// Another database has another local user.
			_user = null;
			await OpenAsync();
		}));

		public void Dispose() => file.Dispose();

		private async Task<UserModel> PrepareOnceAsync()
		{
			if (_user is { } ready) return ready;

			await AloneAsync(async () =>
			{
				if (_user is null) await OpenAsync();
			});

			return _user!;
		}

		private async Task AloneAsync(Func<Task> action)
		{
			await _exclusive.WaitAsync();
			var taken = 0;

			try
			{
				for (; taken < MaxCalls; taken++) await _calls.WaitAsync();

				await action();
			}
			catch (Exception ex) when (ex is DatabaseException or DbException or DbUpdateException or IOException or UnauthorizedAccessException)
			{
				throw Describe(ex);
			}
			finally
			{
				if (taken > 0) _calls.Release(taken);

				_exclusive.Release();
			}
		}

		private async Task OpenAsync()
		{
			await file.PrepareAsync();

			await using var scope = scopes.CreateAsyncScope();
			await scope.ServiceProvider.GetRequiredService<AlgorithmsSeeder>().SeedAsync();

			_user = await FindOrCreateUserAsync(scope.ServiceProvider.GetRequiredService<IUserRepository>());
		}

		// The database belongs to whoever owns the profile it lies in: one user, no password.
		private static async Task<UserModel> FindOrCreateUserAsync(IUserRepository users)
		{
			var existing = await users.GetCredentialsByIdentityAsync(Identity, Identity);

			if (existing is not null) return new UserModel(existing.UserId, existing.DisplayName);

			var name = Environment.UserName;

			if (name.Length > ValidationLimits.DisplayNameLength) name = name[..ValidationLimits.DisplayNameLength];

			try
			{
				var id = await users.CreateWithIdentityAsync(name, null, Identity, Identity);

				return new UserModel(id, name);
			}
			catch (DuplicateKeyException)
			{
				// The other client created it a moment ago.
				var created = await users.GetCredentialsByIdentityAsync(Identity, Identity);

				return new UserModel(created!.UserId, created.DisplayName);
			}
		}

		private static void Guard(Action action)
		{
			try
			{
				action();
			}
			catch (Exception ex) when (ex is DbException or IOException or UnauthorizedAccessException)
			{
				throw Describe(ex);
			}
		}

		private static LocalDataException Describe(Exception exception)
		{
			var cause = exception;

			while (cause is not null and not SqliteException) cause = cause.InnerException;

			var error = (cause as SqliteException)?.SqliteErrorCode switch
			{
				5 or 6 => LocalDataError.Busy,
				11 or 26 => LocalDataError.Damaged,
				_ => LocalDataError.Failed
			};

			return new LocalDataException(error, exception);
		}
	}
}
