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
	public class DeckService(
		IDeckRepository deckRepository,
		ITrainingAlgorithmRegistry algorithmRegistry,
		IAlgorithmRepository algorithmRepository) : IApiDeckService
	{
		public async Task<List<DeckDto>> GetAllAsync(int userId)
			=> (await deckRepository.GetAllAsync(userId)).Select(Describe).ToList();

		public async Task<DeckDto?> GetByIdAsync(int deckId, int userId)
		{
			var deck = await deckRepository.GetByIdAsync(deckId, userId);

			return deck is null ? null : Describe(deck);
		}

		public async Task<Result<DeckDto>> AddAsync(AddDeckRequest request)
		{
			request = request with { Name = request.Name?.Trim()!, LanguageCode = Trim(request.LanguageCode), TranslationLanguageCode = Trim(request.TranslationLanguageCode) };
			if (request.TranslationLanguageCode?.Length > ValidationLimits.LanguageCodeLength)
				return Result<DeckDto>.Failure(
					string.Format(Messages.InvalidDeckDetails, ValidationLimits.DeckNameLength, ValidationLimits.LanguageCodeLength, ValidationLimits.MaxColorRgb),
					ResultErrorKind.Validation, ErrorCodes.Deck.InvalidDetails);

			var algorithm = await ValidateAsync(request.Name, request.LanguageCode, request.AlgorithmCode, request.ColorRgb, request.NewWordsPerDay, request.CardBack);

			if (!algorithm.Successful) return Result<DeckDto>.Failure(algorithm);

			try
			{
				var deckId = await deckRepository.AddAsync(request, algorithm.Value);
				return Result<DeckDto>.Success(Describe(new DeckDto(
					deckId, request.Name, request.LanguageCode, request.AlgorithmCode, 0, request.ColorRgb,
					request.NewWordsPerDay ?? ValidationLimits.DefaultNewWordsPerDay, request.CardBack, request.TranslationLanguageCode)));
			}
			catch (DuplicateKeyException)
			{
				return Result<DeckDto>.Failure(Messages.DeckExists, ResultErrorKind.Conflict, ErrorCodes.Deck.AlreadyExists);
			}
			catch (DomainValidationException ex)
			{
				return Result<DeckDto>.Failure(ex.Message, ResultErrorKind.Validation);
			}
			catch (EntityNotFoundException)
			{
				return Result<DeckDto>.Failure(Messages.DeckNotFound, ResultErrorKind.NotFound, ErrorCodes.Deck.NotFound);
			}
		}

		public async Task<Result> UpdateAsync(UpdateDeckRequest request)
		{
			request = request with { Name = request.Name?.Trim()!, LanguageCode = Trim(request.LanguageCode), TranslationLanguageCode = request.TranslationLanguageCode?.Trim() };
			if (request.TranslationLanguageCode?.Length > ValidationLimits.LanguageCodeLength)
				return Result.Failure(
					string.Format(Messages.InvalidDeckDetails, ValidationLimits.DeckNameLength, ValidationLimits.LanguageCodeLength, ValidationLimits.MaxColorRgb),
					ResultErrorKind.Validation, ErrorCodes.Deck.InvalidDetails);

			var algorithm = await ValidateAsync(request.Name, request.LanguageCode, request.AlgorithmCode, request.ColorRgb, request.NewWordsPerDay, request.CardBack);

			if (!algorithm.Successful) return Result.Failure(algorithm);

			try
			{
				var rowsUpdated = await deckRepository.UpdateAsync(request, algorithm.Value);
				if (rowsUpdated == 0)
				{
					return Result.Failure(
						Messages.DeckNotFound,
						ResultErrorKind.NotFound, ErrorCodes.Deck.NotFound);
				}

				return Result.Success();
			}
			catch (DuplicateKeyException)
			{
				return Result.Failure(Messages.DeckExists, ResultErrorKind.Conflict, ErrorCodes.Deck.AlreadyExists);
			}
			catch (DomainValidationException ex)
			{
				return Result.Failure(ex.Message, ResultErrorKind.Validation);
			}
			catch (EntityNotFoundException)
			{
				return Result.Failure(Messages.DeckNotFound, ResultErrorKind.NotFound, ErrorCodes.Deck.NotFound);
			}
		}

		public async Task<Result> DeleteAsync(int deckId, int userId)
		{
			try
			{
				var deleted = await deckRepository.DeleteAsync(deckId, userId);

				return deleted
					? Result.Success()
					: Result.Failure(Messages.DeckNotFound, ResultErrorKind.NotFound, ErrorCodes.Deck.NotFound);
			}
			catch (DomainValidationException)
			{
				return Result.Failure(Messages.LastDeck, ResultErrorKind.Conflict, ErrorCodes.Deck.LastRemaining);
			}
		}

		private DeckDto Describe(DeckDto deck) => deck with
		{
			HasSchedule = algorithmRegistry.IsKnown(deck.AlgorithmCode)
				&& algorithmRegistry.GetByCode(deck.AlgorithmCode).Info.HasSchedule
		};

		private static string? Trim(string? value) =>
			string.IsNullOrWhiteSpace(value) ? null : value.Trim();

		private async Task<Result<int>> ValidateAsync(string name, string? languageCode, string algorithmCode, int? colorRgb, int? newWordsPerDay, int? cardBack)
		{
			if (string.IsNullOrWhiteSpace(name) || name.Length > ValidationLimits.DeckNameLength || languageCode?.Length > ValidationLimits.LanguageCodeLength || colorRgb is < 0 or > ValidationLimits.MaxColorRgb || newWordsPerDay is < 0 or > ValidationLimits.MaxNewWordsPerDay || cardBack is < 0)
			{
				return Result<int>.Failure(
					string.Format(Messages.InvalidDeckDetails, ValidationLimits.DeckNameLength, ValidationLimits.LanguageCodeLength, ValidationLimits.MaxColorRgb),
					ResultErrorKind.Validation,
					ErrorCodes.Deck.InvalidDetails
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
				ErrorCodes.Deck.UnknownAlgorithm
			);
		}
	}
}
