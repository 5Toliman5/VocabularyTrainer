using System.Data;
using System.Data.Common;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using VocabularyTrainer.Domain.Exceptions;
using VocabularyTrainer.Domain.Models.Pronunciation;
using VocabularyTrainer.Domain.Repositories;

namespace VocabularyTrainer.DataAccess.SqlServer.Repositories
{
	internal sealed class PronunciationRequestRepository(VocabularyTrainerDbContext db) : IPronunciationRequestRepository
	{
		public Task<PronunciationRequestLease?> ClaimAsync(CancellationToken cancellationToken)
		{
			return ExecuteAsync(() => ClaimCoreAsync(cancellationToken));
		}

		public Task<bool> SetDesiredKeyAsync(PronunciationRequestLease lease, byte[] key, CancellationToken cancellationToken)
		{
			return ExecuteAsync(() => SetDesiredKeyCoreAsync(lease, key, cancellationToken));
		}

		public Task<bool> FinishAsync(PronunciationRequestLease lease, byte status, string? errorCode, int? retrySeconds, CancellationToken cancellationToken)
		{
			return ExecuteAsync(() => FinishCoreAsync(lease, status, errorCode, retrySeconds, cancellationToken));
		}

		public Task<bool> EnqueueAsync(int wordId, byte[] desiredKey, CancellationToken cancellationToken)
		{
			return ExecuteAsync(() => EnqueueCoreAsync(wordId, desiredKey, cancellationToken));
		}

		private static async Task<T> ExecuteAsync<T>(Func<Task<T>> action)
		{
			try
			{
				return await action();
			}
			catch (DbException ex)
			{
				throw new DatabaseException("Failed to access pronunciation requests.", ex);
			}
		}
		private async Task<PronunciationRequestLease?> ClaimCoreAsync(CancellationToken cancellationToken)
		{
			var connection = (SqlConnection)db.Database.GetDbConnection();
			await db.Database.OpenConnectionAsync(cancellationToken);
			await using var command = new SqlCommand("""
				SET TRANSACTION ISOLATION LEVEL READ COMMITTED;
				;WITH candidate AS
				(
					SELECT TOP (1) * FROM dbo.PronunciationRequests WITH (UPDLOCK, READPAST, READCOMMITTEDLOCK)
					WHERE (Status IN (0, 4) AND (NextAttemptUtc IS NULL OR NextAttemptUtc <= SYSUTCDATETIME()))
						OR (Status = 1 AND LeaseExpiresUtc <= SYSUTCDATETIME())
					ORDER BY COALESCE(NextAttemptUtc, CreatedUtc), WordId
				)
				UPDATE candidate SET Status=1, LeaseToken=NEWID(), LeaseExpiresUtc=DATEADD(second,120,SYSUTCDATETIME()),
					UpdatedUtc=SYSUTCDATETIME()
				OUTPUT inserted.WordId, inserted.Revision, inserted.LeaseToken;
				""", connection);
			await using var reader = await command.ExecuteReaderAsync(cancellationToken);
			if (!await reader.ReadAsync(cancellationToken)) return null;

			var wordId = reader.GetInt32(0);
			var revision = reader.GetInt64(1);
			var token = reader.GetGuid(2);
			await reader.CloseAsync();
			await using var userCommand = new SqlCommand("SELECT UserId FROM dbo.Words WHERE ID=@wordId", connection);
			userCommand.Parameters.Add("@wordId", SqlDbType.Int).Value = wordId;
			var user = await userCommand.ExecuteScalarAsync(cancellationToken);
			return user is int userId
				? new PronunciationRequestLease(wordId, userId, revision, token)
				: null;
		}

		private async Task<bool> SetDesiredKeyCoreAsync(PronunciationRequestLease lease, byte[] key, CancellationToken cancellationToken)
		{
			return await UpdateLeaseAsync(lease, "DesiredKey=@key, UpdatedUtc=SYSUTCDATETIME()", command =>
				command.Parameters.Add("@key", SqlDbType.Binary, 32).Value = key, cancellationToken);
		}

		private async Task<bool> FinishCoreAsync(PronunciationRequestLease lease, byte status, string? errorCode, int? retrySeconds, CancellationToken cancellationToken)
		{
			if (status is not (0 or 2 or 3 or 4)) throw new ArgumentOutOfRangeException(nameof(status));
			return await UpdateLeaseAsync(lease,
				"Status=@status, LeaseToken=NULL, LeaseExpiresUtc=NULL, LastErrorCode=@error, NextAttemptUtc=CASE WHEN @delay IS NULL THEN NULL ELSE DATEADD(second,@delay,SYSUTCDATETIME()) END, UpdatedUtc=SYSUTCDATETIME()",
				command => AddFinishParameters(command, status, errorCode, retrySeconds), cancellationToken);
		}

		private async Task<bool> EnqueueCoreAsync(int wordId, byte[] desiredKey, CancellationToken cancellationToken)
		{
			var connection = (SqlConnection)db.Database.GetDbConnection();
			await db.Database.OpenConnectionAsync(cancellationToken);
			await using var command = new SqlCommand("""
				SET XACT_ABORT ON;
				SET NOCOUNT ON;
				DECLARE @exists bit=0;
				BEGIN TRANSACTION;
				IF EXISTS (SELECT 1 FROM dbo.Words WITH (UPDLOCK,HOLDLOCK) WHERE ID=@id)
				BEGIN
					IF EXISTS (SELECT 1 FROM dbo.PronunciationRequests WITH (UPDLOCK,HOLDLOCK) WHERE WordId=@id)
					BEGIN
						UPDATE dbo.PronunciationRequests
						SET Revision=Revision+1, DesiredKey=@key, Status=0, AttemptCount=0, NextAttemptUtc=NULL,
							LeaseToken=NULL, LeaseExpiresUtc=NULL, LastErrorCode=NULL, UpdatedUtc=SYSUTCDATETIME()
						WHERE WordId=@id AND ((DesiredKey IS NOT NULL AND DesiredKey<>@key) OR Status IN (2,3));
					END
					ELSE
						INSERT INTO dbo.PronunciationRequests (WordId, DesiredKey, Status) VALUES (@id,@key,0);
					SET @exists=1;
				END
				COMMIT TRANSACTION;
				SELECT @exists;
				""", connection);
			command.Parameters.Add("@id", SqlDbType.Int).Value = wordId;
			command.Parameters.Add("@key", SqlDbType.Binary, 32).Value = desiredKey;
			return (bool)(await command.ExecuteScalarAsync(cancellationToken))!;
		}
		private async Task<bool> UpdateLeaseAsync(PronunciationRequestLease lease, string assignments, Action<SqlCommand> addParameters, CancellationToken cancellationToken)
		{
			var connection = (SqlConnection)db.Database.GetDbConnection();
			await db.Database.OpenConnectionAsync(cancellationToken);
			var sql = $"UPDATE dbo.PronunciationRequests SET {assignments} WHERE WordId=@id AND Revision=@revision AND Status=1 AND LeaseToken=@lease AND LeaseExpiresUtc>SYSUTCDATETIME()";
			await using var command = new SqlCommand(sql, connection);
			command.Parameters.Add("@id", SqlDbType.Int).Value = lease.WordId;
			command.Parameters.Add("@revision", SqlDbType.BigInt).Value = lease.Revision;
			command.Parameters.Add("@lease", SqlDbType.UniqueIdentifier).Value = lease.LeaseToken;
			addParameters(command);
			return await command.ExecuteNonQueryAsync(cancellationToken) == 1;
		}

		private static void AddFinishParameters(SqlCommand command, byte status, string? errorCode, int? retrySeconds)
		{
			command.Parameters.Add("@status", SqlDbType.TinyInt).Value = status;
			command.Parameters.Add("@error", SqlDbType.VarChar, 64).Value = (object?)errorCode ?? DBNull.Value;
			command.Parameters.Add("@delay", SqlDbType.Int).Value = (object?)retrySeconds ?? DBNull.Value;
		}
	}
}
