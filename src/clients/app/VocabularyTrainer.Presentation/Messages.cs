using Common;
using Common.Wrappers;
using VocabularyTrainer.Presentation.Resources;

namespace VocabularyTrainer.Presentation;

public static class Messages
{
	/// <summary>The text shown for a failed result: known codes get the client's own wording.</summary>
	public static string Of(IResult result) => result.ErrorCode switch
	{
		ErrorCodes.Dictionary.NotFound => Strings.DeckNotFound,
		ErrorCodes.Dictionary.AlreadyExists => Strings.DuplicateDictionaryName,
		ErrorCodes.Dictionary.LastRemaining => Strings.CannotDeleteLastDictionary,
		ErrorCodes.Word.AlreadyExists => Strings.DuplicateWord,
		ErrorCodes.Word.Stale => Strings.StaleWord,
		ErrorCodes.Word.NotFound => Strings.MissingWord,
		ErrorCodes.Training.InvalidGrade => Strings.UnsupportedDeckGrade,
		ErrorCodes.Training.UndoUnavailable => Strings.UndoUnavailable,
		_ => result.ErrorMessage,
	};
}
