using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using VocabularyTrainer.Client.Core.Services;

namespace VocabularyTrainer.Presentation;

public static class PresentationServices
{
	/// <summary>The view models. The interface must add <see cref="IDialogs"/> and the data clients; the data page also <see cref="IFilePicker"/> and <see cref="IDataSource"/>.</summary>
	public static void AddPresentation(this IServiceCollection services)
	{
		services.AddScoped<ShellViewModel>();
		services.AddScoped<INavigation>(sp => sp.GetRequiredService<ShellViewModel>());
		services.TryAddSingleton<IErrorLog, NullErrorLog>();
		services.TryAddSingleton<IClientFailures, LocalClientFailures>();
		services.AddScoped<ActionRunner>();
		services.AddScoped<DeckCatalog>();
		services.AddScoped<DeckBacks>();
		services.AddScoped<BackChoice>();
		services.AddScoped<TrainingViewModel>(sp => ActivatorUtilities.CreateInstance<TrainingViewModel>(sp));
		services.AddScoped<IDeckChanges>(sp => sp.GetRequiredService<TrainingViewModel>());
		services.TryAddScoped<ITranslationSuggestionsClient, UnavailableTranslationSuggestionsClient>();
		services.AddScoped<DeckSelection>();
		services.AddScoped<CardEditorViewModel>();
		services.AddScoped<TranslationSuggestionsViewModel>();
		services.AddScoped<DeckSettingsEditor>();
		services.AddScoped<DecksViewModel>();
		services.AddScoped<WordsViewModel>();
		services.AddScoped<AccountViewModel>();
		services.AddScoped<DataViewModel>();
		// Only a head that can wake up and notify registers a platform.
		services.AddScoped<Reminders>(sp => sp.GetService<IReminderPlatform>() is { } platform
			? ActivatorUtilities.CreateInstance<Reminders>(sp, platform)
			: null!);
		services.AddScoped(sp => ActivatorUtilities.CreateInstance<RemindersViewModel>(sp));
	}
}
