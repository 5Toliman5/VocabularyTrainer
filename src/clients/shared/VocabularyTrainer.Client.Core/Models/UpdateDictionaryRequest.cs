namespace VocabularyTrainer.Client.Core.Models
{
	public record UpdateDictionaryRequest
	(
		int DictionaryId,
		string Name,
		string? LanguageCode,
		string AlgorithmCode,
		int? ColorRgb = null,
		int? NewWordsPerDay = null,
		int? CardBack = null,
		string? TranslationLanguageCode = null
	);
}
