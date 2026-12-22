namespace VocabularyTrainer.Domain.Models
{
	public record UpdateWordRequest(
		int WordId,
		int UserId,
		string Value,
		IReadOnlyList<WordTranslationDto> Translations,
		DateTime ExpectedDateModified
	);
}
