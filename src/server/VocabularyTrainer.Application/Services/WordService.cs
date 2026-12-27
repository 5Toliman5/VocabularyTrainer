using VocabularyTrainer.Application.Resources;
using VocabularyTrainer.Application.Abstractions;
using Common;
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
			request = request with { Value = request.Value?.Trim()!, Translations = Trim(request.Translations)! };

			var validated = Validate(request.Value, request.Translations);

			if (!validated.Successful) return Result<int>.Failure(validated);

			try
			{
				var wordId = await wordRepository.AddAsync(request, validated.Value);

				return Result<int>.Success(wordId);
			}
			catch (DuplicateKeyException)
			{
				return Result<int>.Failure(Messages.WordExists, ResultErrorKind.Conflict, ErrorCodes.Word.AlreadyExists);
			}
			catch (EntityNotFoundException)
			{
				return Result<int>.Failure(Messages.DictionaryNotFound, ResultErrorKind.NotFound, ErrorCodes.Dictionary.NotFound);
			}
			catch (DomainValidationException ex)
			{
				return Result<int>.Failure(ex.Message, ResultErrorKind.Validation);
			}
		}

		public async Task<Result> UpdateAsync(UpdateWordRequest request)
		{
			request = request with { Value = request.Value?.Trim()!, Translations = Trim(request.Translations)! };

			var validated = Validate(request.Value, request.Translations);

			if (!validated.Successful) return Result.Failure(validated);

			if (request.ExpectedDateModified == default)
			{
				return Result.Failure(Messages.VersionRequired, ResultErrorKind.Validation, ErrorCodes.Word.VersionRequired);
			}

			try
			{
				var updated = await wordRepository.UpdateAsync(request, validated.Value);

				return updated
					? Result.Success()
					: Result.Failure(Messages.WordNotFound, ResultErrorKind.NotFound, ErrorCodes.Word.NotFound);
			}
			catch (DuplicateKeyException)
			{
				return Result.Failure(Messages.WordExists, ResultErrorKind.Conflict, ErrorCodes.Word.AlreadyExists);
			}
			catch (StaleWordException)
			{
				return Result.Failure(Messages.WordStale, ResultErrorKind.Conflict, ErrorCodes.Word.Stale);
			}
		}

		private static IReadOnlyList<WordTranslationDto>? Trim(IReadOnlyList<WordTranslationDto>? entries) =>
			entries?.Select(entry => entry is null ? null : entry with { Text = entry.Text?.Trim()! }).ToList()!;

		private static Result<string> Validate(string value, IReadOnlyList<WordTranslationDto> entries)
		{
			if (string.IsNullOrWhiteSpace(value) || value.Length > ValidationLimits.WordLength)
			{
				return Result<string>.Failure(
					string.Format(Messages.InvalidWordLength, ValidationLimits.WordLength),
					ResultErrorKind.Validation,
					ErrorCodes.Word.InvalidValue
				);
			}

			if (entries is not { Count: > 0 } || entries.Any(IsInvalid))
			{
				return Result<string>.Failure(
					string.Format(Messages.InvalidEntry, ValidationLimits.TranslationLength),
					ResultErrorKind.Validation,
					ErrorCodes.Word.InvalidTranslation
				);
			}

			if (!entries.Any(entry => entry.Kind == TranslationKind.Translation))
			{
				return Result<string>.Failure(
					Messages.TranslationRequired,
					ResultErrorKind.Validation,
					ErrorCodes.Word.TranslationRequired
				);
			}

			var normalized = WordTextNormalizer.Normalize(value);

			return normalized.Length is 0 or > ValidationLimits.WordLength
				? Result<string>.Failure(Messages.InvalidWord, ResultErrorKind.Validation, ErrorCodes.Word.InvalidValue)
				: Result<string>.Success(normalized);
		}

		public async Task<Result> DeleteAsync(int wordId, int userId)
		{
			try
			{
				var rowsDeleted = await wordRepository.DeleteAsync(wordId, userId);
				if (rowsDeleted == 0)
				{
					return Result.Failure(Messages.WordNotFound, ResultErrorKind.NotFound, ErrorCodes.Word.NotFound);
				}

				return Result.Success();
			}
			catch (EntityNotFoundException)
			{
				return Result.Failure(Messages.WordNotFound, ResultErrorKind.NotFound, ErrorCodes.Word.NotFound);
			}
		}

		private static bool IsInvalid(WordTranslationDto item)
		{
			return string.IsNullOrWhiteSpace(item?.Text) || item.Text.Length > ValidationLimits.TranslationLength || !Enum.IsDefined(item.Kind);
		}
	}
}
