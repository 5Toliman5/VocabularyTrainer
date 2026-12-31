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
	internal sealed class DictionaryRepository(IVocabularyTrainerDbContext dbContext, ISqlDialect dialect) : IDictionaryRepository
	{
		public async Task<List<DictionaryDto>> GetAllAsync(int userId)
		{
			try
			{
				return await dbContext.Dictionaries
					.AsNoTracking()
					.Where(d => d.UserId == userId)
					.OrderBy(d => d.Name)
					.Select(d => new DictionaryDto(
						d.Id, d.Name, d.LanguageCode, d.Algorithm.Code, d.Words.Count, d.ColorRgb, d.NewWordsPerDay, d.CardBack, d.TranslationLanguageCode))
					.ToListAsync();
			}
			catch (DbException ex)
			{
				throw new DatabaseException("Failed to retrieve dictionaries from the database.", ex);
			}
		}

		public async Task<DictionaryDto?> GetByIdAsync(int dictionaryId, int userId)
		{
			try
			{
				return await dbContext.Dictionaries
					.AsNoTracking()
					.Where(d => d.Id == dictionaryId && d.UserId == userId)
					.Select(d => new DictionaryDto(
						d.Id, d.Name, d.LanguageCode, d.Algorithm.Code, d.Words.Count, d.ColorRgb, d.NewWordsPerDay, d.CardBack, d.TranslationLanguageCode))
					.SingleOrDefaultAsync();
			}
			catch (DbException ex)
			{
				throw new DatabaseException("Failed to retrieve dictionary from the database.", ex);
			}
		}

		public async Task<int> AddAsync(AddDictionaryRequest request, int algorithmPersistenceId)
		{
			var entity = new UserDictionary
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
				dbContext.Dictionaries.Add(entity);
				await dbContext.SaveChangesAsync();
				return entity.Id;
			}
			catch (DbUpdateException ex) when (dialect.IsUniqueViolation(ex))
			{
				throw new DuplicateKeyException("A dictionary with this name already exists.", ex);
			}
			catch (DbException ex)
			{
				throw new DatabaseException("Failed to add dictionary to the database.", ex);
			}
		}

		public async Task<int> UpdateAsync(UpdateDictionaryRequest request, int algorithmPersistenceId)
		{
			try
			{
				await using var transaction = await dbContext.Database.BeginTransactionAsync();

				var updated = await dbContext.Dictionaries
					.Where(d => d.Id == request.DictionaryId && d.UserId == request.UserId)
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
					.Where(word => word.DictionaryId == request.DictionaryId && word.UserId == request.UserId)
					.Where(word => word.LanguageCode != language)
					.ExecuteUpdateAsync(setters => setters.SetProperty(word => word.LanguageCode, language));

				await transaction.CommitAsync();

				return updated;
			}
			catch (DbUpdateException ex) when (dialect.IsUniqueViolation(ex))
			{
				throw new DuplicateKeyException("A dictionary with this name already exists.", ex);
			}
			catch (DbException ex) when (dialect.IsUniqueViolation(ex))
			{
				throw new DuplicateKeyException("A dictionary with this name already exists.", ex);
			}
			catch (DbException ex)
			{
				throw new DatabaseException("Failed to update dictionary in the database.", ex);
			}
		}

		public async Task<bool> DeleteAsync(int dictionaryId, int userId)
		{
			try
			{
				var rows = await dbContext.Dictionaries
					.Where(item => item.UserId == userId && item.Id == dictionaryId)
					.ExecuteDeleteAsync();

				return rows > 0;
			}
			catch (DbException ex)
			{
				throw new DatabaseException("Failed to delete dictionary from the database.", ex);
			}
		}
	}
}
