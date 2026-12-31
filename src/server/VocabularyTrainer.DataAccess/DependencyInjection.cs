using Microsoft.Extensions.DependencyInjection;
using VocabularyTrainer.DataAccess.Repositories;
using VocabularyTrainer.Domain.Repositories;

namespace VocabularyTrainer.DataAccess
{
	public static class DependencyInjection
	{
		// The repositories that work with any database. A provider project calls this and adds the
		// context, ISqlDialect and IPronunciationOutbox.
		public static IServiceCollection AddDataAccess(this IServiceCollection services)
		{
			services.AddScoped<IVocabularyTrainerDbContext>(sp => sp.GetRequiredService<VocabularyTrainerDbContext>());

			services.AddScoped<IUserRepository, UserRepository>();
			services.AddScoped<IRefreshTokenRepository, RefreshTokenRepository>();
			services.AddScoped<IAlgorithmRepository, AlgorithmRepository>();
			services.AddScoped<IDictionaryRepository, DictionaryRepository>();
			services.AddScoped<IWordRepository, WordRepository>();
			services.AddScoped<IWordWeightBasedParamsRepository, WordWeightBasedParamsRepository>();
			services.AddScoped<IWordFsrsParamsRepository, WordFsrsParamsRepository>();
			services.AddScoped<IWordLeitnerParamsRepository, WordLeitnerParamsRepository>();
			services.AddScoped<IReminderSettingsRepository, ReminderSettingsRepository>();
			services.AddScoped<ITrainingReviewRepository, TrainingReviewRepository>();

			return services;
		}
	}
}
