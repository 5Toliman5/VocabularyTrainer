namespace VocabularyTrainer.Client.Core.Models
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
		bool HasSchedule = false,
		string? TranslationLanguageCode = null
	)
	{
		public override string ToString()
		{
			return string.IsNullOrEmpty(LanguageCode)
				? Name
				: $"{Name} ({LanguageCode})";
		}
	}
}
