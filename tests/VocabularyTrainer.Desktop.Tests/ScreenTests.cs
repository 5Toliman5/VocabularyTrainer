using Avalonia;
using Microsoft.Extensions.DependencyInjection;
using VocabularyTrainer.Desktop.Fakes;
using VocabularyTrainer.Desktop.Presentation;
using VocabularyTrainer.Desktop.Settings;
using VocabularyTrainer.Desktop.Styling;
using VocabularyTrainer.Desktop.Training;
using VocabularyTrainer.Desktop.Views;

namespace VocabularyTrainer.Desktop.Tests;

/// <summary>Every screen opens in every theme, every language and at the smallest window.</summary>
public sealed class ScreenTests
{
	[Theory]
	[InlineData(TableTheme.Casino, AppLanguage.Russian, 1360, 850)]
	[InlineData(TableTheme.Evening, AppLanguage.English, 1360, 850)]
	[InlineData(TableTheme.Day, AppLanguage.German, 1360, 850)]
	[InlineData(TableTheme.Casino, AppLanguage.German, 1024, 660)]
	[InlineData(TableTheme.Day, AppLanguage.Spanish, 1024, 660)]
	[InlineData(TableTheme.Day, AppLanguage.Russian, 1920, 1010)]
	public Task EveryPage_Opens(TableTheme theme, AppLanguage language, int width, int height) => Headless.Run(async () =>
	{
		var services = AppServices.Build(new FakeBackend(), new UiSettings(null) { Theme = theme, Language = language });
		var root = new AppRoot(services, new Animator { Instant = true });
		var window = Headless.Show(root, width, height);
		await root.StartAsync();
		var shell = root.Session.GetRequiredService<ShellViewModel>();

		foreach (var page in Enum.GetValues<AppPage>())
		{
			shell.GoTo(page);
			await Headless.SettleAsync();
			Assert.Equal(page, shell.Page);
			await Headless.SnapshotAsync(window, $"{page}-{theme}-{language}-{width}".ToLowerInvariant());
		}

		window.Close();
		Look.Apply(Application.Current!, TableTheme.Casino);
	});

	[Fact]
	public Task SignedOut_ShowsTheSignInScreen() => Headless.Run(async () =>
	{
		var services = Headless.Services();
		services.GetRequiredService<FakeAccount>().Remembered = false;
		var root = new AppRoot(services, new Animator { Instant = true });
		var window = Headless.Show(root, 1360, 850);
		await root.StartAsync();

		Assert.Null(root.Table);
		await Headless.SnapshotAsync(window, "sign-in");
		window.Close();
	});

	[Fact]
	public Task WordsAndDecks_ShowWhatWasChosen() => Headless.Run(async () =>
	{
		var root = new AppRoot(Headless.Services(), new Animator { Instant = true });
		var window = Headless.Show(root, 1360, 850);
		await root.StartAsync();
		var shell = root.Session.GetRequiredService<ShellViewModel>();

		shell.GoTo(AppPage.Words);
		await Headless.SettleAsync();
		var words = root.Session.GetRequiredService<WordsViewModel>();
		await words.SelectAsync(words.Items[0]);
		await Headless.SnapshotAsync(window, "words-selected");
		await words.EditAsync();
		await Headless.SnapshotAsync(window, "words-editing");

		shell.GoTo(AppPage.Decks);
		await Headless.SettleAsync();
		var decks = root.Session.GetRequiredService<DecksViewModel>();
		decks.EditDeck();
		await Headless.SnapshotAsync(window, "deck-settings");
		window.Close();
	});
}
