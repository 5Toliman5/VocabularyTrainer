using System.Text.RegularExpressions;
using Microsoft.Data.Sqlite;
using VocabularyTrainer.Client.Core.Services;
using VocabularyTrainer.DataAccess.Sqlite;

namespace VocabularyTrainer.Client.Local.Data
{
	// The file of the local database: what it is, its schema version and its copies.
	// Its owner serialises the calls; other processes are kept out by the lock file.
	internal sealed partial class LocalDatabaseFile(string folder, ILocalSchema schema) : IDisposable
	{
		// PRAGMA application_id: tells our database from any other SQLite file.
		private const int ApplicationId = 0x56545231;
		private const int UpgradeCopies = 3;
		private const string FileName = "vocabulary.db";

		private readonly string _lockPath = Path.Combine(folder, "vocabulary.lock");
		private FileStream? _lock;

		public string DatabasePath { get; } = Path.Combine(folder, FileName);

		// Creates or upgrades the database and keeps it shared from then on.
		public async Task PrepareAsync()
		{
			Directory.CreateDirectory(folder);
			var deadline = DateTime.UtcNow + LocalDataLock.Patience;

			try
			{
				while (true)
				{
					_lock ??= await LocalDataLock.SharedAsync(_lockPath);

					if (IsCurrent(DatabasePath)) return;

					Release();

					// Not waited for: whoever holds it may be doing this very upgrade and then stay.
					using (var alone = LocalDataLock.TryAlone(_lockPath))
					{
						if (alone is not null)
						{
							await UpgradeAsync();
							continue;
						}
					}

					if (DateTime.UtcNow >= deadline) throw new LocalDataException(LocalDataError.InUse);

					await Task.Delay(LocalDataLock.Pause);
				}
			}
			catch
			{
				Release();
				throw;
			}
		}

		public void Backup(string targetPath)
		{
			var target = Path.GetFullPath(targetPath);

			if (string.Equals(target, DatabasePath, StringComparison.OrdinalIgnoreCase))
			{
				throw new LocalDataException(LocalDataError.Failed);
			}

			Copy(DatabasePath, target);
		}

		public async Task RestoreAsync(string sourcePath)
		{
			if (!File.Exists(sourcePath)) throw new LocalDataException(LocalDataError.NotFound);

			Directory.CreateDirectory(folder);
			var staged = Path.Combine(folder, $"{FileName}.restore");

			try
			{
				// The source is only read; everything that can fail happens on a copy of it.
				DeleteDatabase(staged);
				await StageAsync(sourcePath, staged);

				_lock ??= await LocalDataLock.SharedAsync(_lockPath);
				await AloneAsync(() =>
				{
					Replace(staged);

					return Task.CompletedTask;
				});
			}
			finally
			{
				SqliteConnection.ClearAllPools();
				DeleteDatabase(staged);
			}
		}

		public void Dispose() => Release();

		private void Release()
		{
			_lock?.Dispose();
			_lock = null;
		}

		// Trades the shared lock for the exclusive one and back.
		private async Task AloneAsync(Func<Task> action)
		{
			Release();

			try
			{
				using (await LocalDataLock.AloneAsync(_lockPath))
				{
					await action();
				}
			}
			finally
			{
				_lock = await LocalDataLock.SharedAsync(_lockPath);
			}
		}

		// Throws for a file that must not be touched.
		private bool IsCurrent(string path)
		{
			var state = Inspect(path);

			if (state.IsEmpty) return false;

			var known = schema.Migrations;

			if (state.Applied.Except(known).Any()) throw new LocalDataException(LocalDataError.Newer);

			return !known.Except(state.Applied).Any();
		}

		private async Task UpgradeAsync()
		{
			// Whoever held the lock before may have done the work already.
			if (IsCurrent(DatabasePath)) return;

			var state = Inspect(DatabasePath);

			if (!state.IsEmpty && state.Applied.Count > 0)
			{
				Copy(DatabasePath, $"{DatabasePath}.{state.Applied[^1]}.bak");
				DropOldCopies();
			}

			await MigrateAsync(DatabasePath);
		}

		private async Task MigrateAsync(string path)
		{
			// Marked first: an upgrade cut short must still be recognised as ours.
			// EF Core leaves its own lock behind when a process dies in a migration; ours is already exclusive.
			Execute(path, $"PRAGMA application_id = {ApplicationId}; DROP TABLE IF EXISTS \"__EFMigrationsLock\";");

			await schema.MigrateAsync(path);
			Execute(path, "PRAGMA journal_mode = wal");
		}

		private async Task StageAsync(string sourcePath, string staged)
		{
			var state = Inspect(sourcePath);

			// An empty file would silently replace the words with nothing.
			if (state.IsEmpty) throw new LocalDataException(LocalDataError.Foreign);

			Copy(sourcePath, staged);

			if (Scalar(staged, "PRAGMA quick_check") is not "ok") throw new LocalDataException(LocalDataError.Damaged);

			if (!IsCurrent(staged)) await MigrateAsync(staged);

			// Closing the last connection folds the write-ahead log into the file, so it can be moved alone.
			SqliteConnection.ClearAllPools();
		}

		private void Replace(string staged)
		{
			SqliteConnection.ClearAllPools();

			if (File.Exists(DatabasePath))
			{
				var kept = $"{DatabasePath}.before-restore.bak";

				try
				{
					Copy(DatabasePath, kept);
				}
				catch (SqliteException)
				{
					// What cannot be read as a database is kept as it is.
					File.Copy(DatabasePath, $"{DatabasePath}.damaged-{DateTime.Now:yyyyMMddHHmmss}", overwrite: true);
				}

				SqliteConnection.ClearAllPools();
			}

			// A log of the old file must not be applied to the new one; the file itself is replaced in one step.
			DeleteLogs(DatabasePath);
			File.Move(staged, DatabasePath, overwrite: true);
		}

		private static FileState Inspect(string path)
		{
			if (!File.Exists(path) || new FileInfo(path).Length == 0) return new FileState(true, []);

			try
			{
				using var connection = Open(path, SqliteOpenMode.ReadOnly);

				var id = Convert.ToInt32(Scalar(connection, "PRAGMA application_id"));
				var tables = Convert.ToInt32(Scalar(connection, "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table'"));

				if (id == 0 && tables == 0) return new FileState(true, []);

				if (id != ApplicationId) throw new LocalDataException(LocalDataError.Foreign);

				List<string> applied = [];

				if (Scalar(connection, "SELECT COUNT(*) FROM sqlite_master WHERE name = '__EFMigrationsHistory'") is long and > 0)
				{
					using var command = connection.CreateCommand();
					command.CommandText = "SELECT MigrationId FROM __EFMigrationsHistory ORDER BY MigrationId";
					using var reader = command.ExecuteReader();

					while (reader.Read()) applied.Add(reader.GetString(0));
				}

				return new FileState(false, applied);
			}
			catch (SqliteException ex) when (ex.SqliteErrorCode is 11 or 26)
			{
				throw new LocalDataException(LocalDataError.Damaged, ex);
			}
		}

		// The backup of SQLite, not of the file: part of the data may still be in the write-ahead log.
		private static void Copy(string source, string target)
		{
			Directory.CreateDirectory(Path.GetDirectoryName(target)!);
			var partial = $"{target}.partial";

			try
			{
				DeleteDatabase(partial);

				using (var from = Open(source, SqliteOpenMode.ReadOnly))
				using (var to = Open(partial, SqliteOpenMode.ReadWriteCreate))
				{
					from.BackupDatabase(to);

					// A copy is one file that may be carried anywhere.
					Scalar(to, "PRAGMA journal_mode = delete");
				}

				File.Move(partial, target, overwrite: true);
			}
			finally
			{
				DeleteDatabase(partial);
			}
		}

		private void DropOldCopies()
		{
			var old = Directory.GetFiles(folder, $"{FileName}.*.bak")
				.Where(path => UpgradeCopyPattern().IsMatch(Path.GetFileName(path)))
				.OrderByDescending(File.GetLastWriteTimeUtc)
				.Skip(UpgradeCopies);

			foreach (var path in old) File.Delete(path);
		}

		private static void DeleteDatabase(string path)
		{
			File.Delete(path);
			DeleteLogs(path);
		}

		private static void DeleteLogs(string path)
		{
			File.Delete($"{path}-wal");
			File.Delete($"{path}-shm");
			File.Delete($"{path}-journal");
		}

		// Unpooled: a closed connection must really let go of the file.
		private static SqliteConnection Open(string path, SqliteOpenMode mode)
		{
			var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Mode = mode, Pooling = false }.ToString());

			try
			{
				connection.Open();
				// Indexes use the collation of the application, so checking them needs it too.
				SqliteText.Register(connection);
			}
			catch
			{
				connection.Dispose();
				throw;
			}

			return connection;
		}

		private static object? Scalar(string path, string sql)
		{
			using var connection = Open(path, SqliteOpenMode.ReadWrite);

			return Scalar(connection, sql);
		}

		private static object? Scalar(SqliteConnection connection, string sql)
		{
			using var command = connection.CreateCommand();
			command.CommandText = sql;

			return command.ExecuteScalar();
		}

		private static void Execute(string path, string sql)
		{
			using var connection = Open(path, SqliteOpenMode.ReadWriteCreate);
			using var command = connection.CreateCommand();
			command.CommandText = sql;
			command.ExecuteNonQuery();
		}

		[GeneratedRegex(@"^vocabulary\.db\.\d{14}_\w+\.bak$")]
		private static partial Regex UpgradeCopyPattern();

		private sealed record FileState(bool IsEmpty, List<string> Applied);
	}
}
