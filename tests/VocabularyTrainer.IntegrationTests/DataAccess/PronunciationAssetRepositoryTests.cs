using VocabularyTrainer.Domain.Models.Pronunciation;
using VocabularyTrainer.Domain.Repositories;
using VocabularyTrainer.IntegrationTests.Support;

namespace VocabularyTrainer.IntegrationTests.DataAccessTests
{
	public class PronunciationAssetRepositoryTests(DatabaseFixture db) : IClassFixture<DatabaseFixture>
	{
		[Fact]
		public async Task ConcurrentClaimsShareOneAssetAndFenceExpiredLease()
		{
			var identity = PronunciationIdentity.Create("book", "en-US", "kokoro", "af_heart", "1", "wav-24k");
			var descriptor = new PronunciationAssetDescriptor(identity, "en-US", "kokoro", "af_heart", "1", "wav-24k");
			var first = db.Run<IPronunciationAssetRepository, PronunciationAssetClaim>(repo => repo.ClaimAsync(descriptor, default));
			var second = db.Run<IPronunciationAssetRepository, PronunciationAssetClaim>(repo => repo.ClaimAsync(descriptor, default));
			var claims = await Task.WhenAll(first, second);
			Assert.Single(claims, item => item.Kind == PronunciationAssetClaimKind.Claimed);
			Assert.Single(claims, item => item.Kind == PronunciationAssetClaimKind.Busy);
			var oldLease = claims.Single(item => item.Kind == PronunciationAssetClaimKind.Claimed).LeaseToken!.Value;

			var keyHex = Convert.ToHexString(identity.CacheKey);
			await SqlServerFixture.ExecuteAsync(db.ConnectionString,
				$"UPDATE dbo.PronunciationAssets SET LeaseExpiresUtc=DATEADD(second,-1,SYSUTCDATETIME()) WHERE CacheKey=0x{keyHex}");
			var renewed = await db.Run<IPronunciationAssetRepository, PronunciationAssetClaim>(repo => repo.ClaimAsync(descriptor, default));
			Assert.Equal(PronunciationAssetClaimKind.Claimed, renewed.Kind);
			Assert.NotEqual(oldLease, renewed.LeaseToken);

			var bytes = new byte[44];
			"RIFF"u8.CopyTo(bytes);
			"WAVE"u8.CopyTo(bytes.AsSpan(8));
			Assert.False(await db.Run<IPronunciationAssetRepository, bool>(repo => repo.CompleteAsync(identity.CacheKey, oldLease, bytes, default)));
			Assert.True(await db.Run<IPronunciationAssetRepository, bool>(repo => repo.CompleteAsync(identity.CacheKey, renewed.LeaseToken!.Value, bytes, default)));
			var ready = await db.Run<IPronunciationAssetRepository, byte[]?>(repo => repo.GetReadyAsync(identity, default));
			Assert.Equal(bytes, ready);
			var collision = new PronunciationIdentity(identity.CacheKey, [9]);
			await Assert.ThrowsAsync<InvalidOperationException>(async () =>
				await db.Run<IPronunciationAssetRepository, byte[]?>(repo => repo.GetReadyAsync(collision, default)));
		}
		[Fact]
		public async Task CleanupRemovesExpiredReadyAsset()
		{
			var identity = PronunciationIdentity.Create("cleanup", "en-US", "kokoro", "af_heart", "1", "wav-24k");
			var descriptor = new PronunciationAssetDescriptor(identity, "en-US", "kokoro", "af_heart", "1", "wav-24k");
			var claim = await db.Run<IPronunciationAssetRepository, PronunciationAssetClaim>(repo => repo.ClaimAsync(descriptor, default));
			var bytes = new byte[44];
			"RIFF"u8.CopyTo(bytes);
			"WAVE"u8.CopyTo(bytes.AsSpan(8));
			Assert.True(await db.Run<IPronunciationAssetRepository, bool>(repo => repo.CompleteAsync(identity.CacheKey, claim.LeaseToken!.Value, bytes, default)));
			var keyHex = Convert.ToHexString(identity.CacheKey);
			await SqlServerFixture.ExecuteAsync(db.ConnectionString,
				$"UPDATE dbo.PronunciationAssets SET LastAccessUtc=DATEADD(day,-31,SYSUTCDATETIME()) WHERE CacheKey=0x{keyHex}");
			Assert.True(await db.Run<IPronunciationAssetRepository, int>(repo => repo.PurgeExpiredAsync(100, default)) >= 1);
			Assert.Null(await db.Run<IPronunciationAssetRepository, byte[]?>(repo => repo.GetReadyAsync(identity, default)));
		}
		[Fact]
		public async Task FailuresBackOffStopAfterThreeAndRequireCooldownForRetry()
		{
			var identity = PronunciationIdentity.Create("retry", "en-US", "kokoro", "af_heart", "1", "wav-24k");
			var descriptor = new PronunciationAssetDescriptor(identity, "en-US", "kokoro", "af_heart", "1", "wav-24k");
			var keyHex = Convert.ToHexString(identity.CacheKey);

			for (var attempt = 0; attempt < 3; attempt++)
			{
				var claim = await db.Run<IPronunciationAssetRepository, PronunciationAssetClaim>(repo => repo.ClaimAsync(descriptor, default));
				Assert.Equal(PronunciationAssetClaimKind.Claimed, claim.Kind);
				Assert.True(await db.Run<IPronunciationAssetRepository, bool>(repo => repo.FailAsync(identity.CacheKey, claim.LeaseToken!.Value, false, default)));
				if (attempt < 2)
				{
					var busy = await db.Run<IPronunciationAssetRepository, PronunciationAssetClaim>(repo => repo.ClaimAsync(descriptor, default));
					Assert.Equal(PronunciationAssetClaimKind.Busy, busy.Kind);
					Assert.InRange(busy.RetryAfterSeconds!.Value, 3, 120);
					await SqlServerFixture.ExecuteAsync(db.ConnectionString,
						$"UPDATE dbo.PronunciationAssets SET NextAttemptUtc=DATEADD(second,-1,SYSUTCDATETIME()) WHERE CacheKey=0x{keyHex}");
				}
			}

			Assert.Equal(PronunciationAssetClaimKind.Failed,
				await db.Run<IPronunciationAssetRepository, PronunciationAssetClaimKind>(repo => repo.GetStateAsync(identity, default)));
			Assert.False(await db.Run<IPronunciationAssetRepository, bool>(repo => repo.RetryFailedAsync(identity, default)));
			await SqlServerFixture.ExecuteAsync(db.ConnectionString,
				$"UPDATE dbo.PronunciationAssets SET NextAttemptUtc=DATEADD(second,-1,SYSUTCDATETIME()) WHERE CacheKey=0x{keyHex}");
			Assert.True(await db.Run<IPronunciationAssetRepository, bool>(repo => repo.RetryFailedAsync(identity, default)));
			var retry = await db.Run<IPronunciationAssetRepository, PronunciationAssetClaim>(repo => repo.ClaimAsync(descriptor, default));
			Assert.Equal(PronunciationAssetClaimKind.Claimed, retry.Kind);
		}
		[Fact]
		public async Task CleanupRemovesOldExpiredLeasesButKeepsActiveOnes()
		{
			var expired = PronunciationIdentity.Create("expired-lease", "en-US", "kokoro", "af_heart", "1", "wav-24k");
			var active = PronunciationIdentity.Create("active-lease", "en-US", "kokoro", "af_heart", "1", "wav-24k");
			var first = new PronunciationAssetDescriptor(expired, "en-US", "kokoro", "af_heart", "1", "wav-24k");
			var second = new PronunciationAssetDescriptor(active, "en-US", "kokoro", "af_heart", "1", "wav-24k");
			await db.Run<IPronunciationAssetRepository, PronunciationAssetClaim>(repo => repo.ClaimAsync(first, default));
			await db.Run<IPronunciationAssetRepository, PronunciationAssetClaim>(repo => repo.ClaimAsync(second, default));
			var expiredHex = Convert.ToHexString(expired.CacheKey);
			var activeHex = Convert.ToHexString(active.CacheKey);
			await SqlServerFixture.ExecuteAsync(db.ConnectionString, $"""
				UPDATE dbo.PronunciationAssets SET UpdatedUtc=DATEADD(day,-31,SYSUTCDATETIME()), LeaseExpiresUtc=DATEADD(second,-1,SYSUTCDATETIME()) WHERE CacheKey=0x{expiredHex};
				UPDATE dbo.PronunciationAssets SET UpdatedUtc=DATEADD(day,-31,SYSUTCDATETIME()) WHERE CacheKey=0x{activeHex};
				""");
			await db.Run<IPronunciationAssetRepository, int>(repo => repo.PurgeExpiredAsync(100, default));
			Assert.Equal(PronunciationAssetClaimKind.Missing,
				await db.Run<IPronunciationAssetRepository, PronunciationAssetClaimKind>(repo => repo.GetStateAsync(expired, default)));
			Assert.Equal(PronunciationAssetClaimKind.Busy,
				await db.Run<IPronunciationAssetRepository, PronunciationAssetClaimKind>(repo => repo.GetStateAsync(active, default)));
		}
	}
}
