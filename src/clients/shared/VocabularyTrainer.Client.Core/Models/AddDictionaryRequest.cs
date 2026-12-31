namespace VocabularyTrainer.Client.Core.Models
{
	public record AddDictionaryRequest
	(
		string Name,
		string? LanguageCode,
		string AlgorithmCode = AlgorithmCodes.Default,
		int? ColorRgb = null,
		int? NewWordsPerDay = null,
		int? CardBack = null,
		string? TranslationLanguageCode = null
	);
}
