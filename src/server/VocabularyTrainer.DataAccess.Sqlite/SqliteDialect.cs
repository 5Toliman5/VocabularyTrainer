using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using VocabularyTrainer.Domain.Entities;
using VocabularyTrainer.Domain.Models;

namespace VocabularyTrainer.DataAccess.Sqlite
{
	// A transaction here takes the write lock of the whole file when it begins (BEGIN IMMEDIATE),
	// so there are no rows to lock.
	internal sealed class SqliteDialect : ISqlDialect
	{
		private const int PrimaryKeyViolation = 1555;
		private const int UniqueViolation = 2067;

		public bool IsUniqueViolation(Exception exception)
		{
			var error = exception is DbUpdateException update
				? update.InnerException
				: exception;

			return error is SqliteException { SqliteExtendedErrorCode: PrimaryKeyViolation or UniqueViolation };
		}

		public IQueryable<Word> Search(IQueryable<Word> words, string text) =>
			words.Where(w => SqliteText.Contains(w.Value, text) || w.Translations.Any(t => SqliteText.Contains(t.Text, text)));

		// SQLite forgets the collation of a column that comes out of a subquery, so it is named again.
		public IOrderedQueryable<Word> SortByTranslation(IQueryable<Word> words, bool descending) =>
			descending
				? words.OrderByDescending(w => EF.Functions.Collate(
					w.Translations.OrderBy(t => t.Kind != TranslationKind.Translation).ThenBy(t => t.Id).Select(t => t.Text).FirstOrDefault(), SqliteText.Collation))
				: words.OrderBy(w => EF.Functions.Collate(
					w.Translations.OrderBy(t => t.Kind != TranslationKind.Translation).ThenBy(t => t.Id).Select(t => t.Text).FirstOrDefault(), SqliteText.Collation));

		public Task LockUserAsync(IVocabularyTrainerDbContext db, int userId) => Task.CompletedTask;

		public Task<string> LockWordForReviewAsync(IVocabularyTrainerDbContext db, ReviewWordRequest request) =>
			db.Words.AsNoTracking()
				.Where(w => w.Id == request.WordId && w.UserId == request.UserId)
				.Where(w => w.DictionaryId == request.DictionaryId && w.Dictionary.UserId == request.UserId)
				.Select(w => w.Dictionary.Algorithm.Code)
				.SingleOrDefaultAsync();
	}
}
