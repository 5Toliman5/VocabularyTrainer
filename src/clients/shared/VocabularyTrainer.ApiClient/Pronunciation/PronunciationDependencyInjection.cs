using Microsoft.Extensions.DependencyInjection;
using VocabularyTrainer.Client.Core.Pronunciation;

namespace VocabularyTrainer.ApiClient.Pronunciation
{
	public static class PronunciationDependencyInjection
	{
		public static IServiceCollection AddPronunciationClient(this IServiceCollection services)
		{
			services.AddScoped<IPronunciationClient, HttpPronunciationClient>();
			return services;
		}
	}
}
