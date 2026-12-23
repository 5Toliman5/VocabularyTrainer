using Microsoft.Extensions.DependencyInjection;
using VocabularyTrainer.WinApp.Presenter.AddDictionary;
using VocabularyTrainer.WinApp.Presenter.Login;
using VocabularyTrainer.WinApp.Presenter.Main;
using VocabularyTrainer.WinApp.View;

namespace VocabularyTrainer.WinApp.Infrastructure.AppStart
{
	internal static class DependencyResolver
	{
		public static IServiceCollection ConstructServices()
		{
			var config = ConfigLoader.Load();
			var services = new ServiceCollection();

			services.AddVocabularyTrainerServices(config);

			services.AddScoped<IMainFormView, MainForm>();
			services.AddScoped(sp => (MainForm)sp.GetRequiredService<IMainFormView>());
			services.AddScoped<LoginFormPresenter>();
			services.AddScoped<AddDictionaryFormPresenter>();
			services.AddScoped<MainFormPresenter>();

			return services;
		}
	}
}
