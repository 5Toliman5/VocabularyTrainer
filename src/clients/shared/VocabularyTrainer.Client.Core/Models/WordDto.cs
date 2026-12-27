namespace VocabularyTrainer.Client.Core.Models
{
	public record WordDto
	{
		public string? AlgorithmCode { get; init; }
		public IReadOnlyList<ReviewGrade>? SupportedGrades { get; init; }

		/// <summary>Grades after which the card is shown once more in the same batch, as the server says.</summary>
		public IReadOnlyList<ReviewGrade>? RepeatGrades { get; init; }

		public int Id { get; init; }
		public int DictionaryId { get; init; }
		public string DictionaryName { get; init; } = string.Empty;
		public string Value { get; init; } = string.Empty;
		public string LanguageCode { get; init; } = string.Empty;
		public IReadOnlyList<WordTranslationDto> Translations { get; init; } = [];
		public DateTime DateAdded { get; init; }
		public DateTime DateModified { get; init; }
		public string PrimaryTranslation =>
			Translations.FirstOrDefault(t => t.Kind == TranslationKind.Translation)?.Text
				?? Translations.FirstOrDefault()?.Text
				?? string.Empty;
	}
}
