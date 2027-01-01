namespace VocabularyTrainer.Domain.Models
{
	public record UpdateDeckRequest
	(
		int DeckId,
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
