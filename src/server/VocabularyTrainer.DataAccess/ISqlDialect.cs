using System.Data.Common;
using VocabularyTrainer.Domain.Models;

namespace VocabularyTrainer.DataAccess
{
	// What the word, dictionary and training repositories cannot express in provider-neutral EF Core.
	internal interface ISqlDialect
	{
		bool IsUniqueViolation(Exception exception);

		// Call inside a transaction: the locks are held until it ends.
		Task LockUserAsync(IVocabularyTrainerDbContext db, int userId);

		// Returns the dictionary's algorithm code, or null when the word is not in that user's dictionary.
		Task<string?> LockWordForReviewAsync(IVocabularyTrainerDbContext db, ReviewWordRequest request);
	}
}
