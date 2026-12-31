using VocabularyTrainer.Api.Contract.Algorithms;
using VocabularyTrainer.Api.Contract.Auth;
using VocabularyTrainer.Api.Contract.Dictionaries;
using VocabularyTrainer.Api.Contract.Users;
using VocabularyTrainer.Domain.Models;
using VocabularyTrainer.Domain.Models.Auth;
using Words = VocabularyTrainer.Api.Contract.Words;

namespace VocabularyTrainer.Api
{
	internal static class ApiMappings
	{
		public static ClientInfo? ToDomain(this ClientInfoDto? client)
		{
			if (client is null) return null;

			return new ClientInfo(client.ClientType, client.DeviceName);
		}

		public static UserResponse ToResponse(this UserModel user) => new(user.Id, user.DisplayName);

		public static AuthTokensResponse ToResponse(this AuthTokens tokens)
		{
			return new AuthTokensResponse(
				tokens.AccessToken,
				tokens.AccessTokenExpiresAt,
				tokens.RefreshToken,
				tokens.RefreshTokenExpiresAt,
				tokens.User.ToResponse()
			);
		}

		public static UserIdentityResponse ToResponse(this UserIdentityDto identity)
		{
			return new UserIdentityResponse(
				identity.Id,
				identity.Provider,
				identity.ProviderKey,
				identity.CreatedAt,
				identity.LastLoginAt
			);
		}

		public static DictionaryResponse ToResponse(this DictionaryDto dictionary)
		{
			return new DictionaryResponse(
				dictionary.Id,
				dictionary.Name,
				dictionary.LanguageCode,
				dictionary.AlgorithmCode,
				dictionary.WordCount,
				dictionary.ColorRgb,
				dictionary.NewWordsPerDay,
				dictionary.CardBack,
				dictionary.HasSchedule,
				dictionary.TranslationLanguageCode
			);
		}

		public static AlgorithmInfoResponse ToResponse(this AlgorithmInfo algorithm)
		{
			return new AlgorithmInfoResponse(
				algorithm.Code,
				algorithm.DisplayName,
				algorithm.Description,
				(Contract.Algorithms.AlgorithmCost)algorithm.Cost,
				algorithm.SupportedGrades.Select(grade => (Words.ReviewGrade)grade).ToList(),
				algorithm.HasSchedule
			);
		}

		public static GetWordsPagedRequest ToDomain(this Words.GetWordsPagedRequest query, int userId)
		{
			return new GetWordsPagedRequest
			{
				UserId = userId,
				Page = query.Page,
				PageSize = query.PageSize,
				DictionaryId = query.DictionaryId,
				Language = query.Language,
				Search = query.Search,
				DateFrom = query.DateFrom,
				DateTo = query.DateTo,
				SortBy = (WordSortBy)query.SortBy,
				SortDesc = query.SortDesc
			};
		}

		public static WordTranslationDto? ToDomain(this Words.WordTranslationDto? translation)
		{
			if (translation is null) return null;

			return new WordTranslationDto(translation.Text, (TranslationKind)translation.Kind);
		}

		private static Words.WordTranslationDto ToResponse(WordTranslationDto translation)
		{
			return new Words.WordTranslationDto(translation.Text, (Words.TranslationKind)translation.Kind);
		}

		public static Words.WordResponse ToResponse(this WordDto word)
		{
			return new Words.WordResponse(
				word.Id,
				word.DictionaryId,
				word.DictionaryName,
				word.Value,
				word.LanguageCode,
				word.Translations.Select(ToResponse).ToList(),
				word.DateAdded,
				word.DateModified,
				word.AlgorithmCode,
				word.SupportedGrades?.Select(grade => (Words.ReviewGrade)grade).ToList(),
				word.RepeatGrades?.Select(grade => (Words.ReviewGrade)grade).ToList()
			);
		}

		public static Words.WordPageItem ToPageItem(WordDto word)
		{
			return new Words.WordPageItem(
				word.Id,
				word.DictionaryId,
				word.DictionaryName,
				word.Value,
				word.PrimaryTranslation,
				word.LanguageCode,
				word.DateAdded,
				word.DateModified
			);
		}
	}
}
