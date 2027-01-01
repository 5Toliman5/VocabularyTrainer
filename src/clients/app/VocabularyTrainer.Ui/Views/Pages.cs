using Avalonia.Controls;
using Microsoft.Extensions.DependencyInjection;
using VocabularyTrainer.Client.Core.Services;
using VocabularyTrainer.Presentation;
using VocabularyTrainer.Presentation.Resources;
using VocabularyTrainer.Ui.Training;

namespace VocabularyTrainer.Ui.Views;

/// <summary>A page that has been built: its view and what to do each time it is opened.</summary>
internal sealed record OpenPage(Control View, Func<Task>? Enter = null);

/// <summary>Everything the shell knows about a page: a new tab is one more entry in <see cref="Pages.All"/>.</summary>
internal sealed record PageDescriptor(AppPage Page, Func<string> Title, string Icon, Func<IServiceProvider, Animator, OpenPage> Build)
{
	/// <summary>Stands behind a divider, apart from the pages of the cards.</summary>
	public bool SetApart { get; init; }

	/// <summary>Reaches under the bar and leaves the room for it itself.</summary>
	public bool FillsUnderBar { get; init; }

	/// <summary>Shows cards, so a change of their faces or backs builds it anew.</summary>
	public bool ShowsCards { get; init; }

	/// <summary>What it offers depends on other pages, so it is built anew for every visit.</summary>
	public bool Fresh { get; init; }

	/// <summary>Which sessions have it; null means every one.</summary>
	public Func<IServiceProvider, bool>? Offered { get; init; }
}

internal static class Pages
{
	public static IReadOnlyList<PageDescriptor> All { get; } =
	[
		new(AppPage.Training, () => Strings.TrainingPage, "M3 7 L13 4 L18 20 L8 23 Z M14 4 L21 5 L20 19", (services, animator) =>
		{
			var model = services.GetRequiredService<TrainingViewModel>();
			var table = new CasinoTable(model, animator, services.GetService<PronunciationPlayer>());
			return new OpenPage(table, () =>
			{
				table.FocusTable();
				return model.EnterAsync();
			});
		}) { FillsUnderBar = true, ShowsCards = true },
		new(AppPage.Decks, () => Strings.DecksPage, "M4 8 H20 V22 H4 Z M6 5 H18 M8 2 H16 M9 15 H15 M12 12 V18", (services, animator) =>
		{
			var model = services.GetRequiredService<DecksViewModel>();
			var face = services.GetRequiredService<ShellViewModel>().Settings.Face;
			return new OpenPage(new DecksView(model, animator, face), model.EnterAsync);
		}) { ShowsCards = true },
		new(AppPage.Words, () => Strings.MyWordsTitle, "M12 5 C9 3 5 3 3 4 V20 C5 19 9 19 12 21 C15 19 19 19 21 20 V4 C19 3 15 3 12 5 V21", (services, _) =>
		{
			var model = services.GetRequiredService<WordsViewModel>();
			var face = services.GetRequiredService<ShellViewModel>().Settings.Face;
			var view = new WordsView(model, services.GetService<PronunciationPlayer>(), face, services.GetRequiredService<DeckBacks>(), services.GetRequiredService<ShellViewModel>().Settings);
			return new OpenPage(view, view.EnterAsync);
		}) { ShowsCards = true },
		new(AppPage.Appearance, () => Strings.Appearance, "M12 3 C6 3 2 7 2 12 C2 17 6 21 11 21 C14 21 12 17 15 16 C18 15 22 17 22 12 C22 7 18 3 12 3 Z M7 9 H7.5 M12 7 H12.5 M17 9 H17.5 M7 14 H7.5", (services, _) =>
			new OpenPage(new AppearanceView(services.GetRequiredService<ShellViewModel>(), services.GetRequiredService<TrainingViewModel>(),
				services.GetRequiredService<BackChoice>()))) { Fresh = true },
		new(AppPage.Account, () => Strings.Account, "M12 3 C9 3 7 5 7 8 C7 11 9 13 12 13 C15 13 17 11 17 8 C17 5 15 3 12 3 Z M4 22 C4 17 8 15 12 15 C16 15 20 17 20 22", (services, _) =>
		{
			var model = services.GetRequiredService<AccountViewModel>();
			return new OpenPage(new AccountView(model, services.GetRequiredService<ShellViewModel>(), services.GetRequiredService<RemindersViewModel>()), model.EnterAsync);
		}) { SetApart = true, Offered = services => services.GetService<ILocalData>() is null },
		new(AppPage.Data, () => Strings.DataPage, "M4 6 C4 2 20 2 20 6 C20 10 4 10 4 6 V18 C4 22 20 22 20 18 V6 M4 12 C4 16 20 16 20 12", (services, _) =>
			new OpenPage(new DataView(services.GetRequiredService<DataViewModel>(), services.GetRequiredService<ShellViewModel>(),
				services.GetRequiredService<RemindersViewModel>())))
		{ SetApart = true, Offered = services => services.GetService<ILocalData>() is not null },
	];

	public static PageDescriptor Of(AppPage page) => All.First(descriptor => descriptor.Page == page);
}
