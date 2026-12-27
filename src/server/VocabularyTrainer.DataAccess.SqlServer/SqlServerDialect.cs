using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using VocabularyTrainer.Domain.Entities;
using VocabularyTrainer.Domain.Models;

namespace VocabularyTrainer.DataAccess.SqlServer
{
	internal sealed class SqlServerDialect : ISqlDialect
	{
		private const int UniqueConstraintViolation = 2627;
		private const int UniqueIndexViolation = 2601;

		// Bulk updates throw the provider exception directly, SaveChanges wraps it.
		public bool IsUniqueViolation(Exception exception)
		{
			var error = exception is DbUpdateException update
				? update.InnerException
				: exception;

			return error is SqlException sqlException &&
				(sqlException.Number == UniqueConstraintViolation || sqlException.Number == UniqueIndexViolation);
		}

		// The column collation of the database already ignores case in every language.
		public IQueryable<Word> Search(IQueryable<Word> words, string text) =>
			words.Where(w => w.Value.Contains(text) || w.Translations.Any(t => t.Text.Contains(text)));

		public IOrderedQueryable<Word> SortByTranslation(IQueryable<Word> words, bool descending) =>
			descending
				? words.OrderByDescending(w => w.Translations.OrderBy(t => t.Kind != TranslationKind.Translation).ThenBy(t => t.Id).Select(t => t.Text).FirstOrDefault())
				: words.OrderBy(w => w.Translations.OrderBy(t => t.Kind != TranslationKind.Translation).ThenBy(t => t.Id).Select(t => t.Text).FirstOrDefault());

		public Task LockUserAsync(IVocabularyTrainerDbContext db, int userId)
		{
			FormattableString query = $"SELECT ID AS [Value] FROM dbo.Users WITH (UPDLOCK) WHERE ID = {userId}";

			return db.Database.SqlQuery<int>(query).SingleOrDefaultAsync();
		}

		public Task<string?> LockWordForReviewAsync(IVocabularyTrainerDbContext db, ReviewWordRequest request)
		{
			// The word exists even on the first review, when there is no algorithm state to lock yet.
			FormattableString query = $"""
				SELECT a.Code AS [Value]
				FROM dbo.Words AS w WITH (UPDLOCK)
				JOIN dbo.Dictionaries AS d WITH (HOLDLOCK) ON d.ID = w.DictionaryId
				JOIN dbo.Algorithms AS a ON a.ID = d.AlgorithmId
				WHERE w.ID = {request.WordId} AND w.UserId = {request.UserId}
					AND d.ID = {request.DictionaryId} AND d.UserId = {request.UserId}
				""";

			return db.Database.SqlQuery<string>(query).SingleOrDefaultAsync();
		}
	}
}
