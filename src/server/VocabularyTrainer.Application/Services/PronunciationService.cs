using Common;
using Common.Wrappers;
using VocabularyTrainer.Application.Abstractions;
using VocabularyTrainer.Domain.Models.Pronunciation;
using VocabularyTrainer.Domain.Repositories;
using VocabularyTrainer.Domain.Services;

namespace VocabularyTrainer.Application.Services
{
	public sealed class PronunciationService(
		IWordRepository words,
		IPronunciationCatalog catalog,
		IPronunciationAssetRepository assets,
		IPronunciationRequestRepository requests) : IApiPronunciationService
	{
		public async Task<Result<byte[]>> GetAsync(int wordId, int userId, CancellationToken cancellationToken)
		{
			cancellationToken.ThrowIfCancellationRequested();
			var word = await words.GetByIdAsync(wordId, userId);
			cancellationToken.ThrowIfCancellationRequested();
			if (word is null) return Result<byte[]>.Failure("Word not found.", ResultErrorKind.NotFound, ErrorCodes.Word.NotFound);

			var language = PronunciationLanguage.Resolve(word.LanguageCode);
			if (!language.Successful) return Result<byte[]>.Failure(language);

			var descriptor = catalog.Describe(word.Value, language.Value.Locale, language.Value.Voice);
			if (!descriptor.Successful) return Result<byte[]>.Failure(descriptor);

			var identity = descriptor.Value.Identity;
			var audio = await assets.GetReadyAsync(identity, cancellationToken);
			if (audio is not null) return Result<byte[]>.Success(audio);

			var state = await assets.GetStateAsync(identity, cancellationToken);
			if (state == PronunciationAssetClaimKind.Failed)
			{
				if (!await assets.RetryFailedAsync(identity, cancellationToken))
				{
					state = await assets.GetStateAsync(identity, cancellationToken);
					if (state == PronunciationAssetClaimKind.Failed)
					{
						return Result<byte[]>.Failure("Pronunciation generation failed.", ResultErrorKind.Unknown, "pronunciation.provider_error");
					}
				}
			}

			if (state == PronunciationAssetClaimKind.Unavailable)
			{
				return Result<byte[]>.Failure("Pronunciation is unavailable.", ResultErrorKind.Unknown, "pronunciation.unavailable");
			}

			if (state == PronunciationAssetClaimKind.Ready)
			{
				audio = await assets.GetReadyAsync(identity, cancellationToken);
				if (audio is not null) return Result<byte[]>.Success(audio);
			}

			if (!await requests.EnqueueAsync(wordId, identity.CacheKey, cancellationToken))
			{
				return Result<byte[]>.Failure("Word not found.", ResultErrorKind.NotFound, ErrorCodes.Word.NotFound);
			}
			return Result<byte[]>.Failure("Pronunciation is being prepared.", ResultErrorKind.Unknown, "pronunciation.pending");
		}
	}
}
