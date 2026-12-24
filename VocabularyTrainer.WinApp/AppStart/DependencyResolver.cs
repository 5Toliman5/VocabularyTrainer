using Microsoft.Extensions.DependencyInjection;
using VocabularyTrainer.WinApp.Features.Account;
using VocabularyTrainer.WinApp.Features.Decks;
using VocabularyTrainer.WinApp.Features.Decks.NewDeck;
using VocabularyTrainer.WinApp.Features.Login;
using VocabularyTrainer.WinApp.Features.Shell;
using VocabularyTrainer.WinApp.Features.Training;
using VocabularyTrainer.WinApp.Features.Words;

namespace VocabularyTrainer.WinApp.AppStart
{
	internal static class DependencyResolver
	{
		public static IServiceCollection ConstructServices()
		{
			var config = ConfigLoader.Load();
			var services = new ServiceCollection();

			services.AddVocabularyTrainerServices(config);

			AddViews(services);
			AddPresenters(services);

			return services;
		}

		private static void AddViews(IServiceCollection services)
		{
			services.AddScoped<MainForm>();
			services.AddScoped<IShellView>(sp => sp.GetRequiredService<MainForm>());
			services.AddScoped(sp => sp.GetRequiredService<MainForm>().TrainingView);
			services.AddScoped(sp => sp.GetRequiredService<MainForm>().DecksView);
			services.AddScoped(sp => sp.GetRequiredService<MainForm>().AddCardView);
			services.AddScoped(sp => sp.GetRequiredService<MainForm>().MyWordsView);
			services.AddScoped(sp => sp.GetRequiredService<MainForm>().AccountView);
		}

		private static void AddPresenters(IServiceCollection services)
		{
			services.AddScoped<LoginFormPresenter>();
			services.AddScoped<IAddDictionaryPrompt, AddDictionaryFormPresenter>();
			services.AddScoped<ViewActionRunner>();
			services.AddScoped<DeckCatalog>();
			services.AddScoped<TrainingPresenter>();
			services.AddScoped<DecksPresenter>();
			services.AddScoped<AddCardPresenter>();
			services.AddScoped<MyWordsPresenter>();
			services.AddScoped<AccountPresenter>();
			services.AddScoped<MainFormPresenter>();
		}
	}
}
