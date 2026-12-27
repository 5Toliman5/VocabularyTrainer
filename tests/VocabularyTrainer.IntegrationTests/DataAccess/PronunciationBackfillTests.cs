using VocabularyTrainer.IntegrationTests.Support;

namespace VocabularyTrainer.IntegrationTests.DataAccessTests;

public class PronunciationBackfillTests(DatabaseFixture db) : IClassFixture<DatabaseFixture>
{
	[Fact]
	public async Task BackfillQueuesMissingAndFailedWithoutDisturbingReadyOrActiveWork()
	{
		var user = await db.CreateUserAsync();
		var english = await db.CreateDictionaryAsync(user, language: "en");
		var french = await db.CreateDictionaryAsync(user, language: "fr");
		var missing = await db.CreateWordAsync(user, english, "missing");
		var failed = await db.CreateWordAsync(user, english, "failed");
		var evicted = await db.CreateWordAsync(user, english, "evicted");
		var ready = await db.CreateWordAsync(user, english, "ready");
		var active = await db.CreateWordAsync(user, english, "active");
		var unsupported = await db.CreateWordAsync(user, french, "unsupported");
		await SqlServerFixture.ExecuteAsync(db.ConnectionString, $"""
			DELETE dbo.PronunciationRequests WHERE WordId IN ({missing}, {unsupported});
			UPDATE dbo.PronunciationRequests SET Status=3, LastErrorCode='pronunciation.provider_error' WHERE WordId={failed};
			UPDATE dbo.PronunciationRequests SET Status=2 WHERE WordId={evicted};
			INSERT dbo.PronunciationAssets
				(CacheKey, IdentityBytes, Locale, Engine, Voice, ModelVersion, OutputProfile, Status, WavData)
			VALUES (0x1111111111111111111111111111111111111111111111111111111111111111,
				0x01, 'en-US', 'kokoro', 'voice', '1', 'wav', 2, CONVERT(varbinary(max), REPLICATE('x', 44)));
			UPDATE dbo.PronunciationRequests SET Status=2,
				DesiredKey=0x1111111111111111111111111111111111111111111111111111111111111111 WHERE WordId={ready};
			UPDATE dbo.PronunciationRequests SET Status=1, LeaseToken=NEWID(),
				LeaseExpiresUtc=DATEADD(minute, 2, SYSUTCDATETIME()) WHERE WordId={active};
			""");

		await SqlServerFixture.RunScriptAsync(db.ConnectionString, Path.Combine("Tools", "backfill-pronunciation.sql"));
		await SqlServerFixture.RunScriptAsync(db.ConnectionString, Path.Combine("Tools", "backfill-pronunciation.sql"));

		var queued = await SqlServerFixture.ScalarAsync<int>(db.ConnectionString,
			$"SELECT COUNT(*) FROM dbo.PronunciationRequests WHERE WordId IN ({missing},{failed},{evicted}) AND Status=0");
		Assert.Equal(3, queued);
		var preserved = await SqlServerFixture.ScalarAsync<int>(db.ConnectionString,
			$"SELECT COUNT(*) FROM dbo.PronunciationRequests WHERE (WordId={ready} AND Status=2 AND Revision=1) OR (WordId={active} AND Status=1 AND Revision=1)");
		Assert.Equal(2, preserved);
		var skipped = await SqlServerFixture.ScalarAsync<int>(db.ConnectionString,
			$"SELECT COUNT(*) FROM dbo.PronunciationRequests WHERE WordId={unsupported}");
		Assert.Equal(0, skipped);
	}
}
