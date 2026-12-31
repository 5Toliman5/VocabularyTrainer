namespace VocabularyTrainer.Client.Core.Services;

public sealed record TranslationOption(string Text, string? Meaning, string SourceUrl, bool IsApproximate = false);

public interface ITranslationSuggestionsClient
{
	bool Available { get; }
	Task<IReadOnlyList<TranslationOption>> FindAsync(string text, string sourceLanguage, string targetLanguage, CancellationToken cancellationToken);
}
