namespace VocabularyTrainer.Client.Core.Models
{
	public record AddWordRequest
	(
		string Value,
		IReadOnlyList<WordTranslationDto> Translations,
		int DictionaryId
	);
}
