using Common;
using Common.Wrappers;
using VocabularyTrainer.WinForms.Shared;

namespace VocabularyTrainer.WinForms.Features.Shell
{
	internal static class ResultMessages
	{
		public static string DisplayError(IResult result)
		{
			return result.ErrorCode switch
			{
				ErrorCodes.Deck.NotFound => Constants.DeckNotFound,
				ErrorCodes.Deck.AlreadyExists => Constants.DuplicateDeckName,
				ErrorCodes.Deck.LastRemaining => Constants.CannotDeleteLastDeck,
				ErrorCodes.Training.InvalidGrade => Constants.UnsupportedDeckGrade,
				_ => result.ErrorMessage
			};
		}
	}
}
