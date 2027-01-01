namespace VocabularyTrainer.DataAccess.Sqlite
{
	// The local mode has no pronunciation.
	internal sealed class NoPronunciationOutbox : IPronunciationOutbox
	{
		public Task WordAddedAsync(IVocabularyTrainerDbContext db, int wordId) => Task.CompletedTask;

		public Task WordChangedAsync(IVocabularyTrainerDbContext db, int wordId) => Task.CompletedTask;
	}
}
