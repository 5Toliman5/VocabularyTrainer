namespace VocabularyTrainer.Domain.Models
{
	public record DictionaryDto
	(
		int Id,
		string Name,
		string? LanguageCode,
		string AlgorithmCode,
		int WordCount = 0,
		int? ColorRgb = null,
		int NewWordsPerDay = Common.ValidationLimits.DefaultNewWordsPerDay,
		int? CardBack = null,
		string? TranslationLanguageCode = null
	)
	{
		public bool HasSchedule { get; init; }

		public override string ToString() =>
			string.IsNullOrEmpty(LanguageCode) ? Name : $"{Name} ({LanguageCode})";
	}
}
