namespace VocabularyTrainer.DataAccess
{
	// Records that a word needs pronunciation. Called inside the transaction that writes the word,
	// so both are saved or neither. A database without pronunciation does nothing here.
	public interface IPronunciationOutbox
	{
		Task WordAddedAsync(IVocabularyTrainerDbContext db, int wordId);

		Task WordChangedAsync(IVocabularyTrainerDbContext db, int wordId);
	}
}
