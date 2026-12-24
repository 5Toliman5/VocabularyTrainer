using Common;
using Common.Wrappers;
using VocabularyTrainer.WinApp.Shared;

namespace VocabularyTrainer.WinApp.Features.Shell
{
	internal static class ResultMessages
	{
		public static string DisplayError(IResult result)
		{
			return result.ErrorCode switch
			{
				ErrorCodes.Dictionary.NotFound => Constants.DeckNotFound,
				ErrorCodes.Dictionary.AlreadyExists => Constants.DuplicateDictionaryName,
				ErrorCodes.Dictionary.LastRemaining => Constants.CannotDeleteLastDictionary,
				ErrorCodes.Training.InvalidGrade => Constants.UnsupportedDeckGrade,
				_ => result.ErrorMessage
			};
		}
	}
}
