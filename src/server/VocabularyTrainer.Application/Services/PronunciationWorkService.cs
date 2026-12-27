using VocabularyTrainer.Application.Abstractions;
using VocabularyTrainer.Domain.Models.Pronunciation;
using VocabularyTrainer.Domain.Repositories;
using VocabularyTrainer.Domain.Services;

namespace VocabularyTrainer.Application.Services
{
	public sealed class PronunciationWorkService(
		IPronunciationRequestRepository requests,
		IPronunciationAssetRepository assets,
		IWordRepository words,
		IPronunciationCatalog catalog,
		IPronunciationProvider provider) : IPronunciationWorkService
	{
		public async Task<bool> ProcessNextAsync(CancellationToken cancellationToken)
		{
			var lease = await requests.ClaimAsync(cancellationToken);
			if (lease is null) return false;

			var word = await words.GetByIdAsync(lease.WordId, lease.UserId);
			cancellationToken.ThrowIfCancellationRequested();
			if (word is null) return true;

			var language = PronunciationLanguage.Resolve(word.LanguageCode);
			if (!language.Successful)
			{
				await requests.FinishAsync(lease, 3, language.ErrorCode, null, cancellationToken);
				return true;
			}

			var descriptor = catalog.Describe(word.Value, language.Value.Locale, language.Value.Voice);
			if (!descriptor.Successful)
			{
				await requests.FinishAsync(lease, 4, "pronunciation.unavailable", 600, cancellationToken);
				return true;
			}

			var key = descriptor.Value.Identity.CacheKey;
			if (!await requests.SetDesiredKeyAsync(lease, key, cancellationToken)) return true;

			var asset = await assets.ClaimAsync(descriptor.Value, cancellationToken);
			if (asset.Kind == PronunciationAssetClaimKind.Ready)
			{
				await requests.FinishAsync(lease, 2, null, null, cancellationToken);
				return true;
			}

			if (asset.Kind == PronunciationAssetClaimKind.Busy)
			{
				await requests.FinishAsync(lease, 0, null, asset.RetryAfterSeconds ?? 2, cancellationToken);
				return true;
			}

			if (asset.Kind == PronunciationAssetClaimKind.Failed)
			{
				await requests.FinishAsync(lease, 3, "pronunciation.provider_error", null, cancellationToken);
				return true;
			}

			var result = await provider.SynthesizeAsync(lease.UserId, word.Value, language.Value.Locale, language.Value.Voice, cancellationToken);
			if (!result.Successful)
			{
				var unavailable = result.ErrorCode == "pronunciation.unavailable";
				await assets.FailAsync(key, asset.LeaseToken!.Value, unavailable, cancellationToken);
				var failureStatus = unavailable
					? (byte)4
					: (byte)0;
				var failureDelay = unavailable
					? 600
					: 30;
				await requests.FinishAsync(lease, failureStatus, result.ErrorCode, failureDelay, cancellationToken);
				return true;
			}

			var saved = await assets.CompleteAsync(key, asset.LeaseToken!.Value, result.Value, cancellationToken);
			var status = saved
				? (byte)2
				: (byte)0;
			int? delay = saved
				? null
				: 2;
			await requests.FinishAsync(lease, status, null, delay, cancellationToken);
			return true;
		}
	}
}
