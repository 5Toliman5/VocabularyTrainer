using VocabularyTrainer.Application.Abstractions;
using Microsoft.Extensions.DependencyInjection;
using VocabularyTrainer.Application.Services;
using VocabularyTrainer.Application.Services.Algorithms;
using VocabularyTrainer.Application.Services.Auth;
using VocabularyTrainer.Domain.Services;

namespace VocabularyTrainer.Application
{
	public static class DependencyInjection
	{
		// The host must also register ITokenService and IEmailSender, and bind AuthOptions.
		public static IServiceCollection AddApplication(this IServiceCollection services)
		{
			services.AddApplicationCore();
			services.AddAuthScoped();

			return services;
		}

		// Words, decks and training without accounts and sign-in; needs only the repositories.
		public static IServiceCollection AddApplicationCore(this IServiceCollection services)
		{
			services.AddVocabularyTrainerCoreScoped();
			services.AddTrainingAlgorithmsScoped();
			services.AddScoped<IApiTrainingService, TrainingService>();
			services.AddScoped<IApiReminderService, ReminderService>();
			services.AddScoped<AlgorithmsSeeder>();
			services.AddScoped<IApiAlgorithmService, AlgorithmService>();

			return services;
		}

		private static IServiceCollection AddVocabularyTrainerCoreScoped(this IServiceCollection services)
		{
			services.AddScoped<IApiWordService, WordService>();
			services.AddScoped<IApiDictionaryService, DictionaryService>();

			return services;
		}

		private static IServiceCollection AddTrainingAlgorithmsScoped(this IServiceCollection services)
		{
			services.AddScoped<IWordTrainingAlgorithm, WeightBasedAlgorithm>();
			services.AddScoped<IWordTrainingAlgorithm, FsrsAlgorithm>();
			services.AddScoped<IWordTrainingAlgorithm, LeitnerAlgorithm>();
			services.AddScoped<ITrainingAlgorithmRegistry, TrainingAlgorithmRegistry>();

			return services;
		}

		// New sign-in providers: register another IExternalAuthProvider.
		// New code delivery channels (Telegram, Viber for phones): register another IVerificationCodeSender.
		private static IServiceCollection AddAuthScoped(this IServiceCollection services)
		{
			services.AddOptions<AuthOptions>();

			services.AddSingleton<IPasswordHasher, PasswordHasher>();
			services.AddScoped<IVerificationCodeSender, EmailVerificationCodeSender>();
			services.AddScoped<IVerificationCodeService, VerificationCodeService>();
			services.AddScoped<IExternalAuthProviderRegistry, ExternalAuthProviderRegistry>();
			services.AddScoped<IApiAuthService, AuthService>();
			services.AddScoped<IApiUserService, UserService>();
			services.AddScoped<IAuthMaintenanceService, AuthMaintenanceService>();

			return services;
		}
	}
}
