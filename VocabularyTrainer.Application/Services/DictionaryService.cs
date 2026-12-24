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
			var algorithm = await ValidateAsync(request.Name, request.LanguageCode, request.AlgorithmCode, request.ColorRgb);

			if (!algorithm.Successful) return Result<DictionaryDto>.Failure(algorithm);

			try
			{
				var dictionaryId = await dictionaryRepository.AddAsync(request, algorithm.Value);
				return Result<DictionaryDto>.Success(new DictionaryDto(
					dictionaryId, request.Name, request.LanguageCode, request.AlgorithmCode, 0, request.ColorRgb));
			}
			catch (DuplicateKeyException ex)
			{
				return Result<DictionaryDto>.Failure(ex.Message, ResultErrorKind.Conflict, ErrorCodes.Dictionary.AlreadyExists);
			}
			catch (DomainValidationException ex)
			{
				return Result<DictionaryDto>.Failure(ex.Message, ResultErrorKind.Validation);
			}
			catch (EntityNotFoundException ex)
			{
				return Result<DictionaryDto>.Failure(ex.Message, ResultErrorKind.NotFound, ErrorCodes.Dictionary.NotFound);
			}
		}

		public async Task<Result> UpdateAsync(UpdateDictionaryRequest request)
		{
			var algorithm = await ValidateAsync(request.Name, request.LanguageCode, request.AlgorithmCode, request.ColorRgb);

			if (!algorithm.Successful) return Result.Failure(algorithm);

			try
			{
				var rowsUpdated = await dictionaryRepository.UpdateAsync(request, algorithm.Value);
				if (rowsUpdated == 0)
				{
					return Result.Failure(
						$"Dictionary {request.DictionaryId} was not found for user {request.UserId}.",
						ResultErrorKind.NotFound, ErrorCodes.Dictionary.NotFound);
				}

				return Result.Success();
			}
			catch (DuplicateKeyException ex)
			{
				return Result.Failure(ex.Message, ResultErrorKind.Conflict, ErrorCodes.Dictionary.AlreadyExists);
			}
			catch (DomainValidationException ex)
			{
				return Result.Failure(ex.Message, ResultErrorKind.Validation);
			}
			catch (EntityNotFoundException ex)
			{
				return Result.Failure(ex.Message, ResultErrorKind.NotFound, ErrorCodes.Dictionary.NotFound);
			}
		}

		public async Task<Result> DeleteAsync(int dictionaryId, int userId)
		{
			try
			{
				var deleted = await dictionaryRepository.DeleteAsync(dictionaryId, userId);

				return deleted
					? Result.Success()
					: Result.Failure("Dictionary not found.", ResultErrorKind.NotFound, ErrorCodes.Dictionary.NotFound);
			}
			catch (DomainValidationException ex)
			{
				return Result.Failure(ex.Message, ResultErrorKind.Conflict, ErrorCodes.Dictionary.LastRemaining);
			}
		}

		private async Task<Result<int>> ValidateAsync(string name, string? languageCode, string algorithmCode, int? colorRgb)
		{
			if (string.IsNullOrWhiteSpace(name) || name.Length > ValidationLimits.DictionaryNameLength || languageCode?.Length > ValidationLimits.LanguageCodeLength || colorRgb is < 0 or > ValidationLimits.MaxColorRgb)
			{
				return Result<int>.Failure(
					$"Provide a name of 1 to {ValidationLimits.DictionaryNameLength} characters, a language code of at most {ValidationLimits.LanguageCodeLength} characters and an RGB color between 0 and {ValidationLimits.MaxColorRgb}.",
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
				$"Unknown training algorithm '{algorithmCode}'.",
				ResultErrorKind.Validation,
				ErrorCodes.Dictionary.UnknownAlgorithm
			);
		}
	}
}
