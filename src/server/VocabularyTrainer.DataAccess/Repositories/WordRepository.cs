using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using VocabularyTrainer.DataAccess;
using VocabularyTrainer.Domain.Entities;
using VocabularyTrainer.Domain.Exceptions;
using VocabularyTrainer.Domain.Models;
using VocabularyTrainer.Domain.Repositories;

namespace VocabularyTrainer.DataAccess.Repositories
{
	internal sealed class WordRepository(IVocabularyTrainerDbContext dbContext, ISqlDialect dialect, IPronunciationOutbox pronunciation) : IWordRepository
	{
		public async Task<WordDto?> GetByIdAsync(int wordId, int userId)
		{
			try
			{
				return await BaseQuery(dbContext, userId, null)
					.Where(word => word.Id == wordId)
					.Select(WordProjections.ToDto)
					.SingleOrDefaultAsync();
			}
			catch (DbException ex)
			{
				throw new DatabaseException("Failed to retrieve word.", ex);
			}
		}

		public async Task<List<WordDto>> GetAllAsync(int userId, int? deckId = null)
		{
			try
			{
				return await BaseQuery(dbContext, userId, deckId)
					.Select(WordProjections.ToDto)
					.ToListAsync();
			}
			catch (DbException ex)
			{
				throw new DatabaseException("Failed to retrieve words from the database.", ex);
			}
		}

		public async Task<PagedResult<WordDto>> GetPagedAsync(GetWordsPagedRequest request)
		{
			try
			{
				var query = BaseQuery(dbContext, request.UserId, request.DeckId);

				if (!string.IsNullOrWhiteSpace(request.Language))
				{
					query = query.Where(w => w.LanguageCode == request.Language);
				}

				if (request.DateFrom.HasValue)
				{
					query = query.Where(w => w.DateAdded >= request.DateFrom.Value);
				}

				if (request.DateTo.HasValue)
				{
					query = query.Where(w => w.DateAdded <= request.DateTo.Value);
				}

				if (!string.IsNullOrWhiteSpace(request.Search))
				{
					query = dialect.Search(query, request.Search.Trim());
				}

				query = ApplySort(query, request.SortBy, request.SortDesc).ThenBy(word => word.Id);

				var totalCount = await query.CountAsync();

				var items = await query
					.Skip((request.Page - 1) * request.PageSize)
					.Take(request.PageSize)
					.Select(WordProjections.ToDto)
					.ToListAsync();

				return new PagedResult<WordDto>(items, totalCount, request.Page, request.PageSize);
			}
			catch (DbException ex)
			{
				throw new DatabaseException("Failed to retrieve paged words from the database.", ex);
			}
		}

		public async Task<List<WordDto>> GetByIdsAsync(int userId, IReadOnlyCollection<int> wordIds)
		{
			if (wordIds.Count == 0)
			{
				return [];
			}

			try
			{
				return await dbContext.Words
					.AsNoTracking()
					.Where(w => w.UserId == userId && wordIds.Contains(w.Id))
					.Select(WordProjections.ToDto)
					.ToListAsync();
			}
			catch (DbException ex)
			{
				throw new DatabaseException("Failed to retrieve words by ids.", ex);
			}
		}

		public async Task<int> AddAsync(AddWordRequest request, string normalizedText)
		{
			try
			{
				await using var transaction = await dbContext.Database.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead);

				var deck = await dbContext.Decks.AsNoTracking()
					.SingleOrDefaultAsync(item => item.Id == request.DeckId && item.UserId == request.UserId);

				if (deck is null) throw new EntityNotFoundException("Deck not found.");

				var entity = new Word
				{
					UserId = request.UserId,
					DeckId = request.DeckId,
					Value = request.Value,
					NormalizedText = normalizedText,
					LanguageCode = WordConstants.ResolveLanguage(deck.LanguageCode),
					Translations = request.Translations
						.Select(t => new WordTranslation { Text = t.Text, Kind = t.Kind })
						.ToList(),
				};

				dbContext.Words.Add(entity);
				await dbContext.SaveChangesAsync();
				await pronunciation.WordAddedAsync(dbContext, entity.Id);
				await transaction.CommitAsync();

				return entity.Id;
			}
			catch (DbUpdateException ex) when (dialect.IsUniqueViolation(ex))
			{
				throw new DuplicateKeyException(
					"A word with this text already exists in this deck.", ex);
			}
			catch (DbException ex)
			{
				throw new DatabaseException("Failed to add word to the database.", ex);
			}
		}

		public async Task<bool> UpdateAsync(UpdateWordRequest request, string normalizedText)
		{
			try
			{
				await using var transaction = await dbContext.Database.BeginTransactionAsync();

				var word = await dbContext.Words
					.Include(item => item.Translations)
					.SingleOrDefaultAsync(item => item.Id == request.WordId && item.UserId == request.UserId);

				if (word is null) return false;
				if (word.DateModified != request.ExpectedDateModified) throw new StaleWordException();

				word.Value = request.Value;
				word.NormalizedText = normalizedText;

				var now = DateTime.UtcNow;
				word.DateModified = now > word.DateModified
					? now
					: word.DateModified.AddTicks(1);

				word.Translations.Clear();

				foreach (var entry in request.Translations)
				{
					word.Translations.Add(new WordTranslation { Text = entry.Text, Kind = entry.Kind });
				}

				await dbContext.SaveChangesAsync();
				await pronunciation.WordChangedAsync(dbContext, request.WordId);
				await transaction.CommitAsync();

				return true;
			}
			catch (DbUpdateConcurrencyException)
			{
				throw new StaleWordException();
			}
			catch (DbUpdateException ex) when (dialect.IsUniqueViolation(ex))
			{
				throw new DuplicateKeyException("A word with this text already exists in this deck.", ex);
			}
			catch (Exception ex) when (ex is DbException or DbUpdateException)
			{
				throw new DatabaseException("Failed to update word.", ex);
			}
		}

		public async Task<int> DeleteAsync(int wordId, int userId)
		{
			try
			{
				return await dbContext.Words
					.Where(w => w.Id == wordId && w.UserId == userId)
					.ExecuteDeleteAsync();
			}
			catch (DbException ex)
			{
				throw new DatabaseException("Failed to delete word from the database.", ex);
			}
		}

		private static IQueryable<Word> BaseQuery(IVocabularyTrainerDbContext dbContext, int userId, int? deckId)
		{
			IQueryable<Word> q = dbContext.Words.AsNoTracking().Where(w => w.UserId == userId);
			if (deckId.HasValue)
			{
				q = q.Where(w => w.DeckId == deckId.Value);
			}

			return q;
		}

		private IOrderedQueryable<Word> ApplySort(IQueryable<Word> query, WordSortBy sort, bool desc) =>
			sort switch
			{
				WordSortBy.Value => desc ? query.OrderByDescending(w => w.Value) : query.OrderBy(w => w.Value),
				WordSortBy.Translation => dialect.SortByTranslation(query, desc),
				WordSortBy.DeckName => desc ? query.OrderByDescending(w => w.Deck.Name) : query.OrderBy(w => w.Deck.Name),
				WordSortBy.Language => desc ? query.OrderByDescending(w => w.LanguageCode) : query.OrderBy(w => w.LanguageCode),
				WordSortBy.DateAdded => desc ? query.OrderByDescending(w => w.DateAdded) : query.OrderBy(w => w.DateAdded),
				_ => query.OrderByDescending(w => w.DateAdded),
			};
	}
}
