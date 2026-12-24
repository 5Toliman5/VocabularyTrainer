using VocabularyTrainer.Application.Resources;
using VocabularyTrainer.Application.Abstractions;
using Common;
using Common.Wrappers;
using VocabularyTrainer.Domain.Exceptions;
using VocabularyTrainer.Domain.Models;
using VocabularyTrainer.Domain.Repositories;
using VocabularyTrainer.Domain.Services;

namespace VocabularyTrainer.Application.Services
{
	public class DictionaryService(
		IDictionaryRepository dictionaryRepository,
		ITrainingAlgorithmRegistry algorithmRegistry,
		IAlgorithmRepository algorithmRepository) : IApiDictionaryService
	{
		public Task<List<DictionaryDto>> GetAllAsync(int userId)
			=> dictionaryRepository.GetAllAsync(userId);

		public Task<DictionaryDto?> GetByIdAsync(int dictionaryId, int userId)
			=> dictionaryRepository.GetByIdAsync(dictionaryId, userId);

		public async Task<Result<DictionaryDto>> AddAsync(AddDictionaryRequest request)
		{
			var algorithm = await ValidateAsync(request.Name, request.LanguageCode, request.AlgorithmCode, request.ColorRgb, request.NewWordsPerDay);

			if (!algorithm.Successful) return Result<DictionaryDto>.Failure(algorithm);

			try
			{
				var dictionaryId = await dictionaryRepository.AddAsync(request, algorithm.Value);
				return Result<DictionaryDto>.Success(new DictionaryDto(
					dictionaryId, request.Name, request.LanguageCode, request.AlgorithmCode, 0, request.ColorRgb,
					request.NewWordsPerDay ?? ValidationLimits.DefaultNewWordsPerDay));
			}
			catch (DuplicateKeyException ex)
			{
				return Result<DictionaryDto>.Failure(Messages.DictionaryExists, ResultErrorKind.Conflict, ErrorCodes.Dictionary.AlreadyExists);
			}
			catch (DomainValidationException ex)
			{
				return Result<DictionaryDto>.Failure(ex.Message, ResultErrorKind.Validation);
			}
			catch (EntityNotFoundException ex)
			{
				return Result<DictionaryDto>.Failure(Messages.DictionaryNotFound, ResultErrorKind.NotFound, ErrorCodes.Dictionary.NotFound);
			}
		}

		public async Task<Result> UpdateAsync(UpdateDictionaryRequest request)
		{
			var algorithm = await ValidateAsync(request.Name, request.LanguageCode, request.AlgorithmCode, request.ColorRgb, request.NewWordsPerDay);

			if (!algorithm.Successful) return Result.Failure(algorithm);

			try
			{
				var rowsUpdated = await dictionaryRepository.UpdateAsync(request, algorithm.Value);
				if (rowsUpdated == 0)
				{
					return Result.Failure(
						Messages.DictionaryNotFound,
						ResultErrorKind.NotFound, ErrorCodes.Dictionary.NotFound);
				}

				return Result.Success();
			}
			catch (DuplicateKeyException ex)
			{
				return Result.Failure(Messages.DictionaryExists, ResultErrorKind.Conflict, ErrorCodes.Dictionary.AlreadyExists);
			}
			catch (DomainValidationException ex)
			{
				return Result.Failure(ex.Message, ResultErrorKind.Validation);
			}
			catch (EntityNotFoundException ex)
			{
				return Result.Failure(Messages.DictionaryNotFound, ResultErrorKind.NotFound, ErrorCodes.Dictionary.NotFound);
			}
		}

		public async Task<Result> DeleteAsync(int dictionaryId, int userId)
		{
			try
			{
				var deleted = await dictionaryRepository.DeleteAsync(dictionaryId, userId);

				return deleted
					? Result.Success()
					: Result.Failure(Messages.DictionaryNotFound, ResultErrorKind.NotFound, ErrorCodes.Dictionary.NotFound);
			}
			catch (DomainValidationException ex)
			{
				return Result.Failure(Messages.LastDictionary, ResultErrorKind.Conflict, ErrorCodes.Dictionary.LastRemaining);
			}
		}

		private async Task<Result<int>> ValidateAsync(string name, string? languageCode, string algorithmCode, int? colorRgb, int? newWordsPerDay)
		{
			if (string.IsNullOrWhiteSpace(name) || name.Length > ValidationLimits.DictionaryNameLength || languageCode?.Length > ValidationLimits.LanguageCodeLength || colorRgb is < 0 or > ValidationLimits.MaxColorRgb || newWordsPerDay is < 0 or > ValidationLimits.MaxNewWordsPerDay)
			{
				return Result<int>.Failure(
					string.Format(Messages.InvalidDictionaryDetails, ValidationLimits.DictionaryNameLength, ValidationLimits.LanguageCodeLength, ValidationLimits.MaxColorRgb),
					ResultErrorKind.Validation,
					ErrorCodes.Dictionary.InvalidDetails
				);
			}

			if (!string.IsNullOrWhiteSpace(algorithmCode) && algorithmRegistry.IsKnown(algorithmCode))
			{
				var id = await algorithmRepository.GetIdByCodeAsync(algorithmCode);

				if (id.HasValue) return Result<int>.Success(id.Value);
			}

			return Result<int>.Failure(
				string.Format(Messages.UnknownAlgorithm, algorithmCode),
				ResultErrorKind.Validation,
				ErrorCodes.Dictionary.UnknownAlgorithm
			);
		}
	}
}
