using VocabularyTrainer.Client.Core.Services;

namespace VocabularyTrainer.Presentation;

internal sealed class UnavailableTranslationSuggestionsClient : ITranslationSuggestionsClient
{
	public bool Available => false;

	public Task<IReadOnlyList<TranslationOption>> FindAsync(string text, string sourceLanguage, string targetLanguage, CancellationToken cancellationToken)
		=> Task.FromResult<IReadOnlyList<TranslationOption>>([]);
}
