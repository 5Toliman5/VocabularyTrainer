namespace VocabularyTrainer.Domain.Models
{
	public record AddDictionaryRequest
	(
		int UserId,
		string Name,
		string? LanguageCode,
		string AlgorithmCode = AlgorithmCodes.Default,
		int? ColorRgb = null,
		int? NewWordsPerDay = null,
		int? CardBack = null,
		string? TranslationLanguageCode = null
	);
}
