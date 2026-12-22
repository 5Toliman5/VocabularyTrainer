namespace VocabularyTrainer.Client.Core.Models
{
	public record UpdateWordRequest(
		int WordId,
		string Value,
		IReadOnlyList<WordTranslationDto> Translations,
		DateTime ExpectedDateModified
	);
}
