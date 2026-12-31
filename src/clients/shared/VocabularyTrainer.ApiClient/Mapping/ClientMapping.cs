using VocabularyTrainer.Api.Contract.Algorithms;
using VocabularyTrainer.Api.Contract.Dictionaries;
using VocabularyTrainer.Api.Contract.Users;
using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.Client.Core.Models.Auth;
using Wire = VocabularyTrainer.Api.Contract.Words;

namespace VocabularyTrainer.ApiClient
{
	internal static class ClientMapping
	{
		public static WordDto ToWord(Wire.WordResponse item)
		{
			return new WordDto
			{
				Id = item.Id,
				DictionaryId = item.DictionaryId,
				DictionaryName = item.DictionaryName,
				Value = item.Value,
				LanguageCode = item.LanguageCode,
				Translations = item.Translations.Select(ToTranslation).ToList(),
				AlgorithmCode = item.AlgorithmCode,
				SupportedGrades = item.SupportedGrades?.Select(g => (ReviewGrade)g).ToList(),
				RepeatGrades = item.RepeatGrades?.Select(g => (ReviewGrade)g).ToList(),
				DateAdded = ToLocalTime(item.DateAdded),
				DateModified = item.DateModified,
			};
		}

		public static WordDto ToWord(Wire.WordPageItem item)
		{
			List<WordTranslationDto> translations = [];

			if (!string.IsNullOrEmpty(item.PrimaryTranslation))
			{
				translations.Add(new WordTranslationDto(item.PrimaryTranslation));
			}

			return new WordDto
			{
				Id = item.Id,
				DictionaryId = item.DictionaryId,
				DictionaryName = item.DictionaryName,
				Value = item.Value,
				LanguageCode = item.LanguageCode,
				Translations = translations,
				DateAdded = ToLocalTime(item.DateAdded),
				DateModified = item.DateModified,
			};
		}

		// The server sends UTC, usually without a marker. DateModified stays untouched: it is the concurrency token.
		private static DateTime ToLocalTime(DateTime value)
		{
			var utc = value.Kind == DateTimeKind.Unspecified
				? DateTime.SpecifyKind(value, DateTimeKind.Utc)
				: value;

			return utc.ToLocalTime();
		}

		private static WordTranslationDto ToTranslation(Wire.WordTranslationDto item)
		{
			return new WordTranslationDto(item.Text, (TranslationKind)item.Kind);
		}

		public static Wire.WordTranslationDto ToContract(WordTranslationDto item)
		{
			return new Wire.WordTranslationDto(item.Text, (Wire.TranslationKind)item.Kind);
		}

		public static UserIdentityDto ToIdentity(UserIdentityResponse item)
		{
			return new UserIdentityDto(item.Id, item.Provider, item.ProviderKey, item.CreatedAt, item.LastLoginAt);
		}

		public static DictionaryDto ToDictionary(DictionaryResponse item)
		{
			return new DictionaryDto(item.Id, item.Name, item.LanguageCode, item.AlgorithmCode, item.WordCount, item.ColorRgb, item.NewWordsPerDay, item.CardBack, item.HasSchedule, item.TranslationLanguageCode);
		}

		public static AlgorithmInfo ToAlgorithm(AlgorithmInfoResponse item)
		{
			var grades = item.SupportedGrades.Select(g => (ReviewGrade)g).ToList();
			var cost = (Client.Core.Models.AlgorithmCost)item.Cost;

			return new AlgorithmInfo(item.Code, item.DisplayName, item.Description, cost, grades, item.HasSchedule);
		}
	}
}
