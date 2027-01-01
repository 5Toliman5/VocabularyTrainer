using System.Data.Common;
using Common;
using Microsoft.EntityFrameworkCore;
using VocabularyTrainer.DataAccess;
using VocabularyTrainer.Domain.Entities;
using VocabularyTrainer.Domain.Exceptions;
using VocabularyTrainer.Domain.Models;
using VocabularyTrainer.Domain.Repositories;

namespace VocabularyTrainer.DataAccess.Repositories
{
	internal sealed class DeckRepository(IVocabularyTrainerDbContext dbContext, ISqlDialect dialect) : IDeckRepository
	{
		public async Task<List<DeckDto>> GetAllAsync(int userId)
		{
			try
			{
				return await dbContext.Decks
					.AsNoTracking()
					.Where(d => d.UserId == userId)
					.OrderBy(d => d.Name)
					.Select(d => new DeckDto(
						d.Id, d.Name, d.LanguageCode, d.Algorithm.Code, d.Words.Count, d.ColorRgb, d.NewWordsPerDay, d.CardBack, d.TranslationLanguageCode))
					.ToListAsync();
			}
			catch (DbException ex)
			{
				throw new DatabaseException("Failed to retrieve decks from the database.", ex);
			}
		}

		public async Task<DeckDto?> GetByIdAsync(int deckId, int userId)
		{
			try
			{
				return await dbContext.Decks
					.AsNoTracking()
					.Where(d => d.Id == deckId && d.UserId == userId)
					.Select(d => new DeckDto(
						d.Id, d.Name, d.LanguageCode, d.Algorithm.Code, d.Words.Count, d.ColorRgb, d.NewWordsPerDay, d.CardBack, d.TranslationLanguageCode))
					.SingleOrDefaultAsync();
			}
			catch (DbException ex)
			{
				throw new DatabaseException("Failed to retrieve deck from the database.", ex);
			}
		}

		public async Task<int> AddAsync(AddDeckRequest request, int algorithmPersistenceId)
		{
			var entity = new UserDeck
			{
				UserId = request.UserId,
				Name = request.Name,
				LanguageCode = request.LanguageCode,
				TranslationLanguageCode = request.TranslationLanguageCode,
				AlgorithmId = algorithmPersistenceId,
				ColorRgb = request.ColorRgb,
				CardBack = request.CardBack,
				NewWordsPerDay = request.NewWordsPerDay ?? ValidationLimits.DefaultNewWordsPerDay,
			};

			try
			{
				dbContext.Decks.Add(entity);
				await dbContext.SaveChangesAsync();
				return entity.Id;
			}
			catch (DbUpdateException ex) when (dialect.IsUniqueViolation(ex))
			{
				throw new DuplicateKeyException("A deck with this name already exists.", ex);
			}
			catch (DbException ex)
			{
				throw new DatabaseException("Failed to add deck to the database.", ex);
			}
		}

		public async Task<int> UpdateAsync(UpdateDeckRequest request, int algorithmPersistenceId)
		{
			try
			{
				await using var transaction = await dbContext.Database.BeginTransactionAsync();

				var updated = await dbContext.Decks
					.Where(d => d.Id == request.DeckId && d.UserId == request.UserId)
					.ExecuteUpdateAsync(setters => setters
						.SetProperty(d => d.Name, request.Name)
						.SetProperty(d => d.LanguageCode, request.LanguageCode)
						.SetProperty(d => d.TranslationLanguageCode, d => request.TranslationLanguageCode == null ? d.TranslationLanguageCode : request.TranslationLanguageCode == "" ? null : request.TranslationLanguageCode)
						.SetProperty(d => d.AlgorithmId, algorithmPersistenceId)
						.SetProperty(d => d.ColorRgb, d => request.ColorRgb ?? d.ColorRgb)
						.SetProperty(d => d.CardBack, d => request.CardBack ?? d.CardBack)
						.SetProperty(d => d.NewWordsPerDay, d => request.NewWordsPerDay ?? d.NewWordsPerDay));

				if (updated == 0) return 0;

				var language = WordConstants.ResolveLanguage(request.LanguageCode);

				await dbContext.Words
					.Where(word => word.DeckId == request.DeckId && word.UserId == request.UserId)
					.Where(word => word.LanguageCode != language)
					.ExecuteUpdateAsync(setters => setters.SetProperty(word => word.LanguageCode, language));

				await transaction.CommitAsync();

				return updated;
			}
			catch (DbUpdateException ex) when (dialect.IsUniqueViolation(ex))
			{
				throw new DuplicateKeyException("A deck with this name already exists.", ex);
			}
			catch (DbException ex) when (dialect.IsUniqueViolation(ex))
			{
				throw new DuplicateKeyException("A deck with this name already exists.", ex);
			}
			catch (DbException ex)
			{
				throw new DatabaseException("Failed to update deck in the database.", ex);
			}
		}

		public async Task<bool> DeleteAsync(int deckId, int userId)
		{
			try
			{
				var rows = await dbContext.Decks
					.Where(item => item.UserId == userId && item.Id == deckId)
					.ExecuteDeleteAsync();

				return rows > 0;
			}
			catch (DbException ex)
			{
				throw new DatabaseException("Failed to delete deck from the database.", ex);
			}
		}
	}
}
