using System.Net.Http.Json;
using VocabularyTrainer.Api.Contract.Translations;
using VocabularyTrainer.Client.Core.Services;

namespace VocabularyTrainer.ApiClient.Clients;

internal sealed class HttpTranslationSuggestionsClient(HttpClient client) : ITranslationSuggestionsClient
{
	public bool Available => true;

	public async Task<IReadOnlyList<TranslationOption>> FindAsync(string text, string sourceLanguage, string targetLanguage, CancellationToken cancellationToken)
	{
		var request = new TranslationLookupRequest(text, sourceLanguage, targetLanguage, IncludeApproximate: true);
		using var response = await client.PostAsJsonAsync("api/v1/translation-suggestions", request, cancellationToken);
		response.EnsureSuccessStatusCode();
		var items = await response.Content.ReadFromJsonAsync<List<TranslationSuggestionResponse>>(cancellationToken: cancellationToken) ?? [];
		return items.Select(item => new TranslationOption(item.Text, item.Meaning, item.SourceUrl, item.IsApproximate)).ToArray();
	}
}
