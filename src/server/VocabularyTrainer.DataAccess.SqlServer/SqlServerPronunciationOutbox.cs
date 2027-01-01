using Microsoft.EntityFrameworkCore;

namespace VocabularyTrainer.DataAccess.SqlServer
{
	internal sealed class SqlServerPronunciationOutbox : IPronunciationOutbox
	{
		public Task WordAddedAsync(IVocabularyTrainerDbContext db, int wordId) =>
			db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO dbo.PronunciationRequests (WordId, Status) VALUES ({wordId}, 0)");

		public Task WordChangedAsync(IVocabularyTrainerDbContext db, int wordId) =>
			db.Database.ExecuteSqlInterpolatedAsync($"""
				UPDATE dbo.PronunciationRequests
				SET Revision = Revision + 1, DesiredKey = NULL, Status = 0, AttemptCount = 0,
					NextAttemptUtc = NULL, LeaseToken = NULL, LeaseExpiresUtc = NULL,
					LastErrorCode = NULL, UpdatedUtc = SYSUTCDATETIME()
				WHERE WordId = {wordId};
				IF @@ROWCOUNT = 0
					INSERT INTO dbo.PronunciationRequests (WordId, Status) VALUES ({wordId}, 0);
				""");
	}
}
