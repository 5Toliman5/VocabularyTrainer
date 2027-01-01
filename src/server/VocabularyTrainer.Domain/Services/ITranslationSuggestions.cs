namespace VocabularyTrainer.Domain.Services;

public sealed record TranslationSuggestion(string Text, string? Meaning, string SourceUrl, bool IsApproximate = false);

public interface ITranslationSuggestions
{
	Task<IReadOnlyList<TranslationSuggestion>> FindAsync(string text, string sourceLanguage, string targetLanguage, CancellationToken cancellationToken);
}
