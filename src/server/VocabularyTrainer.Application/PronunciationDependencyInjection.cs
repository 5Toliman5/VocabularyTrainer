using Microsoft.Extensions.DependencyInjection;
using VocabularyTrainer.Application.Abstractions;
using VocabularyTrainer.Application.Services;

namespace VocabularyTrainer.Application
{
	public static class PronunciationDependencyInjection
	{
		public static IServiceCollection AddPronunciationApplication(this IServiceCollection services)
		{
			services.AddScoped<IApiPronunciationService, PronunciationService>();
			services.AddScoped<IPronunciationWorkService, PronunciationWorkService>();
			return services;
		}
	}
}
