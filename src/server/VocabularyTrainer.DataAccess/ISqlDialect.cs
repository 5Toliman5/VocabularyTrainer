using System.Data.Common;
using VocabularyTrainer.Domain.Entities;
using VocabularyTrainer.Domain.Models;

namespace VocabularyTrainer.DataAccess
{
	// What the word, deck and training repositories cannot express in provider-neutral EF Core.
	// Each database has its own implementation.
	public interface ISqlDialect
	{
		bool IsUniqueViolation(Exception exception);

		// Words whose text or one of whose translations contains the text, ignoring case.
		IQueryable<Word> Search(IQueryable<Word> words, string text);

		// By the text of the first translation, in the order that a column of translations has.
		IOrderedQueryable<Word> SortByTranslation(IQueryable<Word> words, bool descending);

		// Call inside a transaction: the locks are held until it ends.
		Task LockUserAsync(IVocabularyTrainerDbContext db, int userId);

		// Returns the deck's algorithm code, or null when the word is not in that user's deck.
		Task<string?> LockWordForReviewAsync(IVocabularyTrainerDbContext db, ReviewWordRequest request);
	}
}
