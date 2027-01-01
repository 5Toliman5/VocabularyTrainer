using Common;
using Common.Wrappers;
using VocabularyTrainer.Presentation.Resources;

namespace VocabularyTrainer.Presentation;

public static class Messages
{
	/// <summary>The text shown for a failed result: known codes get the client's own wording.</summary>
	public static string Of(IResult result) => result.ErrorCode switch
	{
		ErrorCodes.Deck.NotFound => Strings.DeckNotFound,
		ErrorCodes.Deck.AlreadyExists => Strings.DuplicateDeckName,
		ErrorCodes.Deck.LastRemaining => Strings.CannotDeleteLastDeck,
		ErrorCodes.Word.AlreadyExists => Strings.DuplicateWord,
		ErrorCodes.Word.Stale => Strings.StaleWord,
		ErrorCodes.Word.NotFound => Strings.MissingWord,
		ErrorCodes.Training.InvalidGrade => Strings.UnsupportedDeckGrade,
		ErrorCodes.Training.UndoUnavailable => Strings.UndoUnavailable,
		_ => result.ErrorMessage,
	};
}
