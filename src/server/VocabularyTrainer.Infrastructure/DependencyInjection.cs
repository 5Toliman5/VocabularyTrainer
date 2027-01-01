using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using VocabularyTrainer.Domain.Services;
using VocabularyTrainer.Infrastructure.Email;
using VocabularyTrainer.Infrastructure.Pronunciation;
using VocabularyTrainer.Infrastructure.Translations;

namespace VocabularyTrainer.Infrastructure
{
	public static class DependencyInjection
	{
		public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
		{
			services.Configure<SmtpOptions>(configuration.GetSection(SmtpOptions.SectionName));
			services.AddSingleton<IEmailSender, SmtpEmailSender>();
			services.Configure<LocalSpeechOptions>(configuration.GetSection("Pronunciation"));
			services.AddSingleton<IPronunciationProvider, LocalSpeechProvider>();
			services.AddSingleton<IPronunciationCatalog, LocalSpeechCatalog>();
			services.AddSingleton<ITranslationSuggestions>(_ => new WiktionaryTranslationSuggestions(new HttpClient { Timeout = TimeSpan.FromSeconds(10) }));

			return services;
		}
	}
}
