using Common.Wrappers;
using VocabularyTrainer.Domain.Models;

namespace VocabularyTrainer.Application.Services
{
	internal static class PronunciationLanguage
	{
		public static Result<(string Locale, string Voice)> Resolve(string? languageCode)
		{
			var language = languageCode?.Trim();
			if (string.IsNullOrEmpty(language) || language.Equals(WordConstants.UnknownLanguage, StringComparison.OrdinalIgnoreCase))
			{
				return Result<(string, string)>.Failure("Word language is not specified.", ResultErrorKind.Validation, "pronunciation.language_missing");
			}

			var selection = language.ToLowerInvariant() switch
			{
				"en" or "en-us" => ("en-US", "af_heart"),
				"en-gb" => ("en-GB", "bf_emma"),
				"de" or "de-de" => ("de-DE", "eva_k"),
				"es" or "es-es" => ("es-ES", "ef_dora"),
				"ru" or "ru-ru" => ("ru-RU", "xenia"),
				_ => (null, null),
			};

			if (selection.Item1 is null)
			{
				return Result<(string, string)>.Failure("Word language is not supported.", ResultErrorKind.Validation, "pronunciation.language_unsupported");
			}

			return Result<(string, string)>.Success((selection.Item1, selection.Item2!));
		}
	}
}
