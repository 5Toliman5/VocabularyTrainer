using Microsoft.Extensions.DependencyInjection;
using VocabularyTrainer.Application;
using VocabularyTrainer.Application.Abstractions;
using VocabularyTrainer.Application.Services.Algorithms;
using VocabularyTrainer.Domain.Repositories;
using VocabularyTrainer.Domain.Services;

namespace VocabularyTrainer.UnitTests.ApplicationTests;

public class DependencyInjectionTests
{
	// The local mode has no accounts, so these must not ask for anything that serves sign-in.
	[Fact]
	public void AddApplicationCore_NeedsOnlyTheRepositoriesOfWordsAndTraining()
	{
		var services = new ServiceCollection();
		services.AddApplicationCore();

		Type[] external =
		[
			typeof(IWordRepository), typeof(IDictionaryRepository), typeof(IAlgorithmRepository),
			typeof(IWordWeightBasedParamsRepository), typeof(IWordFsrsParamsRepository), typeof(IWordLeitnerParamsRepository), typeof(ITrainingReviewRepository), typeof(IReminderSettingsRepository),
		];

		foreach (var type in external)
		{
			services.AddScoped(type, _ => Substitute.For([type], []));
		}

		using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
		using var scope = provider.CreateScope();

		Type[] used =
		[
			typeof(IApiWordService), typeof(IApiDictionaryService), typeof(IApiTrainingService), typeof(IApiReminderService),
			typeof(IApiAlgorithmService), typeof(AlgorithmsSeeder),
		];

		Assert.All(used, type => Assert.NotNull(scope.ServiceProvider.GetRequiredService(type)));
	}

	[Fact]
	public void AddApplication_ResolvesEveryServiceTheApiUses()
	{
		var services = new ServiceCollection();
		services.AddApplication();

		Type[] external =
		[
			typeof(IWordRepository), typeof(IDictionaryRepository), typeof(IAlgorithmRepository),
			typeof(IWordWeightBasedParamsRepository), typeof(IWordFsrsParamsRepository), typeof(IWordLeitnerParamsRepository), typeof(ITrainingReviewRepository), typeof(IReminderSettingsRepository),
			typeof(IUserRepository), typeof(IUserIdentityRepository), typeof(IRefreshTokenRepository),
			typeof(IVerificationCodeRepository), typeof(ITokenService), typeof(IEmailSender),
		];

		foreach (var type in external)
		{
			services.AddScoped(type, _ => Substitute.For([type], []));
		}

		using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
		using var scope = provider.CreateScope();

		Type[] used =
		[
			typeof(IApiWordService), typeof(IApiDictionaryService), typeof(IApiTrainingService), typeof(IApiReminderService), typeof(IApiAuthService),
			typeof(IApiUserService), typeof(IApiAlgorithmService), typeof(AlgorithmsSeeder), typeof(IAuthMaintenanceService),
		];

		Assert.All(used, type => Assert.NotNull(scope.ServiceProvider.GetRequiredService(type)));

		var registry = scope.ServiceProvider.GetRequiredService<ITrainingAlgorithmRegistry>();
		Assert.Equal([FsrsAlgorithm.Code, LeitnerAlgorithm.Code, WeightBasedAlgorithm.Code], registry.All.Select(a => a.Info.Code));
	}
}
