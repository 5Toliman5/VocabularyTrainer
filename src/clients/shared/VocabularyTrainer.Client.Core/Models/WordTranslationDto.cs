namespace VocabularyTrainer.Client.Core.Models
{
	public record WordTranslationDto(string Text, TranslationKind Kind = TranslationKind.Translation);
}
