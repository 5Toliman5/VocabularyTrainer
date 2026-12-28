using Microsoft.Extensions.DependencyInjection;
using VocabularyTrainer.Presentation;
using VocabularyTrainer.Ui.Views;

namespace VocabularyTrainer.Ui;

public static class UiServices
{
	/// <summary>The screens and their view models, one set per account. The data clients are the head's choice.</summary>
	public static void AddScreens(this IServiceCollection services)
	{
		services.AddPresentation();
		services.AddScoped<DialogHost>();
		services.AddScoped<IDialogs>(sp => sp.GetRequiredService<DialogHost>());
		services.AddScoped<IFilePicker>(sp => sp.GetRequiredService<DialogHost>());
	}
}
