namespace VocabularyTrainer.Api.Contract.Words
{
	public record UpdateWordRequest(
		string Value,
		IReadOnlyList<WordTranslationDto> Translations,
		DateTime ExpectedDateModified
	);
}
