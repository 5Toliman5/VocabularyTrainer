using System.Data;
using System.Data.Common;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using VocabularyTrainer.Domain.Exceptions;
using VocabularyTrainer.Domain.Models.Pronunciation;
using VocabularyTrainer.Domain.Repositories;

namespace VocabularyTrainer.DataAccess.SqlServer.Repositories
{
	internal sealed class PronunciationAssetRepository(VocabularyTrainerDbContext db) : IPronunciationAssetRepository
	{
		public Task<PronunciationAssetClaim> ClaimAsync(PronunciationAssetDescriptor asset, CancellationToken cancellationToken)
		{
			return ExecuteAsync(() => ClaimCoreAsync(asset, cancellationToken));
		}

		public Task<bool> CompleteAsync(byte[] cacheKey, Guid leaseToken, byte[] wavData, CancellationToken cancellationToken)
		{
			return ExecuteAsync(() => CompleteCoreAsync(cacheKey, leaseToken, wavData, cancellationToken));
		}

		public Task<bool> FailAsync(byte[] cacheKey, Guid leaseToken, bool unavailable, CancellationToken cancellationToken)
		{
			return ExecuteAsync(() => FailCoreAsync(cacheKey, leaseToken, unavailable, cancellationToken));
		}

		public Task<PronunciationAssetClaimKind> GetStateAsync(PronunciationIdentity identity, CancellationToken cancellationToken)
		{
			return ExecuteAsync(() => GetStateCoreAsync(identity, cancellationToken));
		}

		public Task<bool> RetryFailedAsync(PronunciationIdentity identity, CancellationToken cancellationToken)
		{
			return ExecuteAsync(() => RetryFailedCoreAsync(identity, cancellationToken));
		}

		public Task<int> PurgeExpiredAsync(int batchSize, CancellationToken cancellationToken)
		{
			return ExecuteAsync(() => PurgeExpiredCoreAsync(batchSize, cancellationToken));
		}

		public Task<byte[]?> GetReadyAsync(PronunciationIdentity identity, CancellationToken cancellationToken)
		{
			return ExecuteAsync(() => GetReadyCoreAsync(identity, cancellationToken));
		}

		private static async Task<T> ExecuteAsync<T>(Func<Task<T>> action)
		{
			try
			{
				return await action();
			}
			catch (DbException ex)
			{
				throw new DatabaseException("Failed to access pronunciation assets.", ex);
			}
		}
		private async Task<PronunciationAssetClaim> ClaimCoreAsync(PronunciationAssetDescriptor asset, CancellationToken cancellationToken)
		{
			var connection = (SqlConnection)db.Database.GetDbConnection();
			await db.Database.OpenConnectionAsync(cancellationToken);
			await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
			await using var select = new SqlCommand("""
				SELECT IdentityBytes, Status, WavData, LeaseExpiresUtc, NextAttemptUtc, SYSUTCDATETIME(), AttemptCount
				FROM dbo.PronunciationAssets WITH (UPDLOCK, HOLDLOCK)
				WHERE CacheKey = @key
				""", connection, transaction);
			select.Parameters.Add("@key", SqlDbType.Binary, 32).Value = asset.Identity.CacheKey;
			await using var reader = await select.ExecuteReaderAsync(cancellationToken);
			var exists = await reader.ReadAsync(cancellationToken);
			byte status = 0;
			byte[]? audio = null;
			DateTime? leaseExpires = null;
			DateTime? nextAttempt = null;
			var now = DateTime.MinValue;
			byte attempts = 0;

			if (exists)
			{
				var storedIdentity = (byte[])reader.GetValue(0);
				if (!storedIdentity.AsSpan().SequenceEqual(asset.Identity.IdentityBytes)) throw new InvalidOperationException("Pronunciation identity mismatch.");
				status = reader.GetByte(1);
				audio = reader.IsDBNull(2)
					? null
					: (byte[])reader.GetValue(2);
				leaseExpires = reader.IsDBNull(3)
					? null
					: reader.GetDateTime(3);
				nextAttempt = reader.IsDBNull(4)
					? null
					: reader.GetDateTime(4);
				now = reader.GetDateTime(5);
				attempts = reader.GetByte(6);
			}

			await reader.CloseAsync();
			if (exists && status == 2)
			{
				await transaction.CommitAsync(cancellationToken);
				return new PronunciationAssetClaim(PronunciationAssetClaimKind.Ready, Audio: audio);
			}

			if (exists && status == 3)
			{
				await transaction.CommitAsync(cancellationToken);
				return new PronunciationAssetClaim(PronunciationAssetClaimKind.Failed);
			}

			if (exists && nextAttempt > now)
			{
				var retrySeconds = Math.Max(2, (int)Math.Ceiling((nextAttempt!.Value - now).TotalSeconds));
				await transaction.CommitAsync(cancellationToken);
				return new PronunciationAssetClaim(PronunciationAssetClaimKind.Busy, RetryAfterSeconds: retrySeconds);
			}

			if (exists && status == 1 && leaseExpires > now)
			{
				await transaction.CommitAsync(cancellationToken);
				return new PronunciationAssetClaim(PronunciationAssetClaimKind.Busy, RetryAfterSeconds: 2);
			}

			if (exists && status != 4 && attempts >= 3)
			{
				await using var failed = new SqlCommand("UPDATE dbo.PronunciationAssets SET Status=3, LeaseToken=NULL, LeaseExpiresUtc=NULL, NextAttemptUtc=DATEADD(minute,10,SYSUTCDATETIME()), LastErrorCode='pronunciation.provider_error', UpdatedUtc=SYSUTCDATETIME() WHERE CacheKey=@key", connection, transaction);
				failed.Parameters.Add("@key", SqlDbType.Binary, 32).Value = asset.Identity.CacheKey;
				await failed.ExecuteNonQueryAsync(cancellationToken);
				await transaction.CommitAsync(cancellationToken);
				return new PronunciationAssetClaim(PronunciationAssetClaimKind.Failed);
			}

			var lease = Guid.NewGuid();
			var sql = exists
				? "UPDATE dbo.PronunciationAssets SET Status=1, LeaseToken=@lease, LeaseExpiresUtc=DATEADD(second,120,SYSUTCDATETIME()), AttemptCount=CASE WHEN Status=4 THEN 1 ELSE AttemptCount+1 END, NextAttemptUtc=NULL, UpdatedUtc=SYSUTCDATETIME() WHERE CacheKey=@key"
				: "INSERT INTO dbo.PronunciationAssets (CacheKey, IdentityBytes, Locale, Engine, Voice, ModelVersion, OutputProfile, Status, LeaseToken, LeaseExpiresUtc, AttemptCount) VALUES (@key,@identity,@locale,@engine,@voice,@version,@profile,1,@lease,DATEADD(second,120,SYSUTCDATETIME()),1)";
			await using var claim = new SqlCommand(sql, connection, transaction);
			claim.Parameters.Add("@key", SqlDbType.Binary, 32).Value = asset.Identity.CacheKey;
			claim.Parameters.Add("@lease", SqlDbType.UniqueIdentifier).Value = lease;

			if (!exists)
			{
				claim.Parameters.Add("@identity", SqlDbType.VarBinary, 4096).Value = asset.Identity.IdentityBytes;
				claim.Parameters.Add("@locale", SqlDbType.VarChar, 10).Value = asset.Locale;
				claim.Parameters.Add("@engine", SqlDbType.VarChar, 32).Value = asset.Engine;
				claim.Parameters.Add("@voice", SqlDbType.NVarChar, 128).Value = asset.Voice;
				claim.Parameters.Add("@version", SqlDbType.NVarChar, 128).Value = asset.ModelVersion;
				claim.Parameters.Add("@profile", SqlDbType.VarChar, 64).Value = asset.OutputProfile;
			}

			await claim.ExecuteNonQueryAsync(cancellationToken);
			await transaction.CommitAsync(cancellationToken);
			return new PronunciationAssetClaim(PronunciationAssetClaimKind.Claimed, lease);
		}

		private async Task<bool> CompleteCoreAsync(byte[] cacheKey, Guid leaseToken, byte[] wavData, CancellationToken cancellationToken)
		{
			ArgumentNullException.ThrowIfNull(wavData);
			if (wavData.Length is < 44 or > 2_000_000 || !wavData.AsSpan(0, 4).SequenceEqual("RIFF"u8) || !wavData.AsSpan(8, 4).SequenceEqual("WAVE"u8))
			{
				throw new ArgumentException("Invalid WAV data.", nameof(wavData));
			}
			var connection = (SqlConnection)db.Database.GetDbConnection();
			await db.Database.OpenConnectionAsync(cancellationToken);
			await using var command = new SqlCommand("""
				UPDATE dbo.PronunciationAssets SET Status=2, WavData=@audio, LeaseToken=NULL,
					LeaseExpiresUtc=NULL, LastErrorCode=NULL, UpdatedUtc=SYSUTCDATETIME(), LastAccessUtc=SYSUTCDATETIME()
				WHERE CacheKey=@key AND Status=1 AND LeaseToken=@lease AND LeaseExpiresUtc>SYSUTCDATETIME()
				""", connection);
			command.Parameters.Add("@key", SqlDbType.Binary, 32).Value = cacheKey;
			command.Parameters.Add("@lease", SqlDbType.UniqueIdentifier).Value = leaseToken;
			command.Parameters.Add("@audio", SqlDbType.VarBinary, -1).Value = wavData;
			return await command.ExecuteNonQueryAsync(cancellationToken) == 1;
		}

		private async Task<bool> FailCoreAsync(byte[] cacheKey, Guid leaseToken, bool unavailable, CancellationToken cancellationToken)
		{
			var connection = (SqlConnection)db.Database.GetDbConnection();
			await db.Database.OpenConnectionAsync(cancellationToken);
			await using var command = new SqlCommand("""
				UPDATE dbo.PronunciationAssets
				SET Status=CASE WHEN @unavailable=1 THEN 4 WHEN AttemptCount>=3 THEN 3 ELSE 0 END,
					NextAttemptUtc=CASE WHEN @unavailable=1 THEN DATEADD(minute,10,SYSUTCDATETIME())
						WHEN AttemptCount>=3 THEN DATEADD(minute,10,SYSUTCDATETIME()) WHEN AttemptCount=1 THEN DATEADD(second,30,SYSUTCDATETIME())
						ELSE DATEADD(minute,2,SYSUTCDATETIME()) END,
					LastErrorCode=CASE WHEN @unavailable=1 THEN 'pronunciation.unavailable' ELSE 'pronunciation.provider_error' END,
					LeaseToken=NULL, LeaseExpiresUtc=NULL, UpdatedUtc=SYSUTCDATETIME()
				WHERE CacheKey=@key AND Status=1 AND LeaseToken=@lease AND LeaseExpiresUtc>SYSUTCDATETIME()
				""", connection);
			command.Parameters.Add("@key", SqlDbType.Binary, 32).Value = cacheKey;
			command.Parameters.Add("@lease", SqlDbType.UniqueIdentifier).Value = leaseToken;
			command.Parameters.Add("@unavailable", SqlDbType.Bit).Value = unavailable;
			return await command.ExecuteNonQueryAsync(cancellationToken) == 1;
		}

		private async Task<PronunciationAssetClaimKind> GetStateCoreAsync(PronunciationIdentity identity, CancellationToken cancellationToken)
		{
			var connection = (SqlConnection)db.Database.GetDbConnection();
			await db.Database.OpenConnectionAsync(cancellationToken);
			await using var command = new SqlCommand("SELECT IdentityBytes, Status FROM dbo.PronunciationAssets WHERE CacheKey=@key", connection);
			command.Parameters.Add("@key", SqlDbType.Binary, 32).Value = identity.CacheKey;
			await using var reader = await command.ExecuteReaderAsync(cancellationToken);
			if (!await reader.ReadAsync(cancellationToken)) return PronunciationAssetClaimKind.Missing;

			var storedIdentity = (byte[])reader.GetValue(0);
			if (!storedIdentity.AsSpan().SequenceEqual(identity.IdentityBytes)) throw new InvalidOperationException("Pronunciation identity mismatch.");
			return reader.GetByte(1) switch
			{
				2 => PronunciationAssetClaimKind.Ready,
				3 => PronunciationAssetClaimKind.Failed,
				4 => PronunciationAssetClaimKind.Unavailable,
				_ => PronunciationAssetClaimKind.Busy,
			};
		}
		private async Task<bool> RetryFailedCoreAsync(PronunciationIdentity identity, CancellationToken cancellationToken)
		{
			var connection = (SqlConnection)db.Database.GetDbConnection();
			await db.Database.OpenConnectionAsync(cancellationToken);
			await using var command = new SqlCommand("""
				UPDATE dbo.PronunciationAssets SET Status=0, AttemptCount=0, NextAttemptUtc=NULL,
					LastErrorCode=NULL, UpdatedUtc=SYSUTCDATETIME()
				WHERE CacheKey=@key AND IdentityBytes=@identity AND DATALENGTH(IdentityBytes)=@length
					AND Status=3 AND NextAttemptUtc<=SYSUTCDATETIME()
				""", connection);
			command.Parameters.Add("@key", SqlDbType.Binary, 32).Value = identity.CacheKey;
			command.Parameters.Add("@identity", SqlDbType.VarBinary, 4096).Value = identity.IdentityBytes;
			command.Parameters.Add("@length", SqlDbType.Int).Value = identity.IdentityBytes.Length;
			return await command.ExecuteNonQueryAsync(cancellationToken) == 1;
		}
		private async Task<int> PurgeExpiredCoreAsync(int batchSize, CancellationToken cancellationToken)
		{
			if (batchSize is < 1 or > 1000) throw new ArgumentOutOfRangeException(nameof(batchSize));
			var connection = (SqlConnection)db.Database.GetDbConnection();
			await db.Database.OpenConnectionAsync(cancellationToken);
			await using var command = new SqlCommand("""
				SET TRANSACTION ISOLATION LEVEL READ COMMITTED;
				DELETE TOP (@batch) FROM dbo.PronunciationAssets WITH (READPAST, READCOMMITTEDLOCK)
				WHERE (Status=2 AND LastAccessUtc<DATEADD(day,-30,SYSUTCDATETIME()))
					OR (Status IN (0,3,4) AND UpdatedUtc<DATEADD(day,-30,SYSUTCDATETIME()))
					OR (Status=1 AND LeaseExpiresUtc<=SYSUTCDATETIME() AND UpdatedUtc<DATEADD(day,-30,SYSUTCDATETIME()));
				""", connection);
			command.Parameters.Add("@batch", SqlDbType.Int).Value = batchSize;
			return await command.ExecuteNonQueryAsync(cancellationToken);
		}
		private async Task<byte[]?> GetReadyCoreAsync(PronunciationIdentity identity, CancellationToken cancellationToken)
		{
			var connection = (SqlConnection)db.Database.GetDbConnection();
			await db.Database.OpenConnectionAsync(cancellationToken);
			await using var command = new SqlCommand("""
				UPDATE dbo.PronunciationAssets SET LastAccessUtc=SYSUTCDATETIME()
				OUTPUT inserted.IdentityBytes, inserted.WavData
				WHERE CacheKey=@key AND Status=2
				""", connection);
			command.Parameters.Add("@key", SqlDbType.Binary, 32).Value = identity.CacheKey;
			await using var reader = await command.ExecuteReaderAsync(cancellationToken);
			if (!await reader.ReadAsync(cancellationToken)) return null;

			var storedIdentity = (byte[])reader.GetValue(0);
			if (!storedIdentity.AsSpan().SequenceEqual(identity.IdentityBytes)) throw new InvalidOperationException("Pronunciation identity mismatch.");
			return (byte[])reader.GetValue(1);
		}
	}
}
