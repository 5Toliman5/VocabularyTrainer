using System.Globalization;
using System.Net.Http.Headers;

namespace VocabularyTrainer.ApiClient
{
	// Asks the API to answer, and to write its emails, in the caller's UI language.
	internal sealed class AcceptLanguageHandler(HttpMessageHandler inner) : DelegatingHandler(inner)
	{
		protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
		{
			var language = CultureInfo.CurrentUICulture.Name;

			// The invariant culture has no name.
			if (language.Length > 0 && request.Headers.AcceptLanguage.Count == 0)
			{
				request.Headers.AcceptLanguage.Add(new StringWithQualityHeaderValue(language));
			}

			return base.SendAsync(request, token);
		}
	}
}
