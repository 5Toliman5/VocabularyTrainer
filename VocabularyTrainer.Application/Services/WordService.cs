using VocabularyTrainer.Application.Abstractions;
using Common.Wrappers;
using VocabularyTrainer.Domain.Exceptions;
using VocabularyTrainer.Domain.Models;
using VocabularyTrainer.Domain.Repositories;

namespace VocabularyTrainer.Application.Services
{
	public class WordService(IWordRepository wordRepository) : IApiWordService
	{
		public Task<WordDto?> GetByIdAsync(int wordId, int userId)
			=> wordRepository.GetByIdAsync(wordId, userId);

		public Task<List<WordDto>> GetAllAsync(int userId, int? dictionaryId = null)
			=> wordRepository.GetAllAsync(userId, dictionaryId);

		public Task<PagedResult<WordDto>> GetPagedAsync(GetWordsPagedRequest request)
			=> wordRepository.GetPagedAsync(request);

		public async Task<Result<int>> AddAsync(AddWordRequest request)
		{
			var validated = Validate(request.Value, request.Translations);

			if (!validated.Successful) return Result<int>.Failure(validated);

			try
			{
				var wordId = await wordRepository.AddAsync(request, validated.Value);

				return Result<int>.Success(wordId);
			}
			catch (DuplicateKeyException ex)
			{
				return Result<int>.Failure(ex.Message, ResultErrorKind.Conflict, "word.already_exists");
			}
			catch (EntityNotFoundException ex)
			{
				return Result<int>.Failure(ex.Message, ResultErrorKind.NotFound, "dictionary.not_found");
			}
			catch (DomainValidationException ex)
			{
				return Result<int>.Failure(ex.Message, ResultErrorKind.Validation);
			}
		}

		public async Task<Result> UpdateAsync(UpdateWordRequest request)
		{
			var validated = Validate(request.Value, request.Translations);

			if (!validated.Successful) return Result.Failure(validated);

			if (request.ExpectedDateModified == default)
			{
				return Result.Failure("ExpectedDateModified is required.", ResultErrorKind.Validation, "word.version_required");
			}

			try
			{
				var updated = await wordRepository.UpdateAsync(request, validated.Value);

				return updated
					? Result.Success()
					: Result.Failure("Word not found.", ResultErrorKind.NotFound, "word.not_found");
			}
			catch (DuplicateKeyException ex)
			{
				return Result.Failure(ex.Message, ResultErrorKind.Conflict, "word.already_exists");
			}
			catch (StaleWordException ex)
			{
				return Result.Failure(ex.Message, ResultErrorKind.Conflict, "word.stale");
			}
		}

		private static Result<string> Validate(string value, IReadOnlyList<WordTranslationDto> entries)
		{
			if (string.IsNullOrWhiteSpace(value) || value.Length > 200)
			{
				return Result<string>.Failure(
					"Word value must contain 1 to 200 characters.",
					ResultErrorKind.Validation,
					"word.invalid_value"
				);
			}

			if (entries is not { Count: > 0 } || entries.Any(IsInvalid))
			{
				return Result<string>.Failure(
					"Each entry must have a valid kind and 1 to 500 characters.",
					ResultErrorKind.Validation,
					"word.invalid_translation"
				);
			}

			if (!entries.Any(entry => entry.Kind == TranslationKind.Translation))
			{
				return Result<string>.Failure(
					"At least one translation is required.",
					ResultErrorKind.Validation,
					"word.translation_required"
				);
			}

			var normalized = WordTextNormalizer.Normalize(value);

			return normalized.Length is 0 or > 200
				? Result<string>.Failure("Invalid normalized word.", ResultErrorKind.Validation, "word.invalid_value")
				: Result<string>.Success(normalized);
		}

		public async Task<Result> DeleteAsync(int wordId, int userId)
		{
			try
			{
				var rowsDeleted = await wordRepository.DeleteAsync(wordId, userId);
				if (rowsDeleted == 0)
				{
					return Result.Failure($"Word {wordId} was not found.", ResultErrorKind.NotFound, "word.not_found");
				}

				return Result.Success();
			}
			catch (EntityNotFoundException ex)
			{
				return Result.Failure(ex.Message, ResultErrorKind.NotFound, "word.not_found");
			}
		}

		private static bool IsInvalid(WordTranslationDto item)
		{
			return string.IsNullOrWhiteSpace(item?.Text) || item.Text.Length > 500 || !Enum.IsDefined(item.Kind);
		}
	}
}
