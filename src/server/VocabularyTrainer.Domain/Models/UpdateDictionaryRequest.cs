namespace VocabularyTrainer.Domain.Models
{
	public record UpdateDictionaryRequest
	(
		int DictionaryId,
		int UserId,
		string Name,
		string? LanguageCode,
		string AlgorithmCode,
		int? ColorRgb = null,
		int? NewWordsPerDay = null,
		int? CardBack = null,
		string? TranslationLanguageCode = null
	);
}
