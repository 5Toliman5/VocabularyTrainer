using Microsoft.AspNetCore.Localization;

namespace VocabularyTrainer.Api.Infrastructure
{
	internal static class RequestLanguage
	{
		// Only Accept-Language selects the language of texts; parsing and formatting stay the same for every client.
		public static RequestLocalizationOptions Options()
		{
			var options = new RequestLocalizationOptions()
				.SetDefaultCulture("en-US")
				.AddSupportedCultures("en-US")
				.AddSupportedUICultures("en-US", "ru", "de", "es");

			options.RequestCultureProviders = [new AcceptLanguageHeaderRequestCultureProvider()];

			return options;
		}
	}
}
