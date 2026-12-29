using Avalonia.Controls;
using Avalonia.VisualTree;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using VocabularyTrainer.Client.Core.Services;
using VocabularyTrainer.Presentation;
using VocabularyTrainer.Presentation.Resources;
using VocabularyTrainer.Presentation.Settings;
using VocabularyTrainer.SampleData;
using VocabularyTrainer.Ui.Training;
using VocabularyTrainer.Ui.Views;
using Xunit;

namespace VocabularyTrainer.Desktop.Tests;

/// <summary>The local mode as a person meets it, over a real database in a temporary folder.</summary>
public sealed class LocalModeTests : IDisposable
{
	private readonly string _folder = Directory.CreateTempSubdirectory("vt-local-").FullName;
	private readonly FakePicker _picker = new();

	private string Database => Path.Combine(_folder, "vocabulary.db");

	[Fact]
	public Task OfflineOnly_IgnoresServerPreferenceAndHidesAccount() => OnHost(local: false, async (window, host, settings) =>
	{
		Assert.True(settings.LocalMode);
		Assert.Null(host.Root.SignIn);
		Assert.True(File.Exists(Database));
		host.Root.Session.GetRequiredService<ShellViewModel>().GoTo(AppPage.Data);
		await Headless.SettleAsync();
		Assert.Null(Find(window, Strings.UseAccount));
		Assert.False(host.Root.Session.GetRequiredService<DataViewModel>().CanUseAccount);
		host.Open(local: false);
		await StartedAsync(host);
		Assert.True(settings.LocalMode);
		Assert.Null(host.Root.SignIn);
	}, canUseServer: false);

	[Fact]
	public Task SignInScreen_LeadsToTheLocalModeWithoutAnyForm() => OnHost(local: false, async (window, host, settings) =>
	{
		Assert.NotNull(host.Root.SignIn);
		await Headless.SnapshotAsync(window, "local-sign-in");

		Press(window, Strings.UseWithoutAccount);
		await StartedAsync(host);

		Assert.True(settings.LocalMode);
		Assert.Null(host.Root.SignIn);
		Assert.True(File.Exists(Database));
		Assert.NotNull(Find(window, Strings.DataPage));
		Assert.Null(Find(window, Strings.Account));
	});

	// Someone with a saved session never sees the sign-in screen, so the account page leads there too.
	[Fact]
	public Task AccountPage_LeadsToTheLocalModeAndBack() => OnHost(local: false, async (window, host, settings) =>
	{
		host.Root.Session.GetRequiredService<ShellViewModel>().GoTo(AppPage.Account);
		await Headless.SettleAsync();
		await Headless.SnapshotAsync(window, "local-account");

		Press(window, Strings.UseWithoutAccount);
		await StartedAsync(host);
		Assert.True(settings.LocalMode);

		host.Root.Session.GetRequiredService<DataViewModel>().UseAccount();
		await StartedAsync(host);
		Assert.False(settings.LocalMode);
	}, signedIn: true);

	[Fact]
	public Task FirstDeck_IsMadeFromTheScreens() => OnHost(local: true, async (window, host, _) =>
	{
		var shell = host.Root.Session.GetRequiredService<ShellViewModel>();
		shell.GoTo(AppPage.Decks);
		await Headless.SettleAsync();

		await NewDeckAsync(host, "First");

		var decks = await host.Root.Session.GetRequiredService<IDictionariesClient>().GetAllAsync();
		Assert.Equal("First", Assert.Single(decks).Name);
	});

	[Fact]
	public Task DataPage_SavesACopyAndRestoresIt() => OnHost(local: true, async (window, host, _) =>
	{
		await NewDeckAsync(host, "Kept");
		host.Root.Session.GetRequiredService<ShellViewModel>().GoTo(AppPage.Data);
		await Headless.SettleAsync();
		await Headless.SnapshotAsync(window, "local-data");
		_picker.Path = Path.Combine(_folder, "copy.db");

		await host.Root.Session.GetRequiredService<DataViewModel>().SaveCopyAsync();
		Assert.True(File.Exists(_picker.Path));

		await NewDeckAsync(host, "Added later");
		var restoring = host.Root.Session.GetRequiredService<DataViewModel>().RestoreAsync();
		await Headless.SettleAsync();
		Press(window, Strings.RestoreAction);
		await restoring;
		await StartedAsync(host);

		var decks = await host.Root.Session.GetRequiredService<IDictionariesClient>().GetAllAsync();
		Assert.Equal("Kept", Assert.Single(decks).Name);
	});

	[Fact]
	public Task DamagedDatabase_IsExplainedAndTheAccountStaysReachable()
	{
		File.WriteAllText(Database, new string('x', 4096));

		return OnHost(local: true, async (window, host, settings) =>
		{
			Assert.Contains(Strings.LocalDataDamaged, window.GetVisualDescendants().OfType<TextBlock>().Select(text => text.Text));
			await Headless.SnapshotAsync(window, "local-damaged");

			Press(window, Strings.UseAccount);
			await StartedAsync(host);

			Assert.False(settings.LocalMode);
			Assert.NotNull(host.Root.SignIn);
			Assert.Equal(4096, new FileInfo(Database).Length);
		});
	}

	[Theory]
	[InlineData(AppLanguage.Russian)]
	[InlineData(AppLanguage.German)]
	[InlineData(AppLanguage.Spanish)]
	public Task DataPage_FitsTheSmallestWindow(AppLanguage language) => OnHost(local: true, async (window, host, _) =>
	{
		host.Root.Session.GetRequiredService<ShellViewModel>().GoTo(AppPage.Data);
		await Headless.SettleAsync();

		var page = window.GetVisualDescendants().OfType<ScrollViewer>().First(view => view.IsEffectivelyVisible);
		Assert.True(page.Extent.Width <= page.Viewport.Width + 1);
		await Headless.SnapshotAsync(window, $"local-data-{language}".ToLowerInvariant());
	}, language);

	[Fact]
	public void CardBacks_AreRememberedApartForEachMode()
	{
		var path = Path.Combine(_folder, "settings.json");
		var settings = new UiSettings(path);
		settings.SetDeckBack(1, CardBack.Gold);

		settings.LocalMode = true;
		Assert.Equal(CardBack.Classic, settings.DeckBack(1));
		settings.SetDeckBack(1, CardBack.Cube);

		var restored = new UiSettings(path);
		Assert.Equal((true, CardBack.Cube), (restored.LocalMode, restored.DeckBack(1)));
		restored.LocalMode = false;
		Assert.Equal(CardBack.Gold, restored.DeckBack(1));
	}

	public void Dispose()
	{
		SqliteConnection.ClearAllPools();
		try
		{
			Directory.Delete(_folder, recursive: true);
		}
		catch (IOException)
		{
			// A connection of a test beside this one may still be pooled; the folder is in the temp directory.
		}
	}

	// The head's own host, with the sample data in place of the server.
	private Task OnHost(bool local, Func<Window, ModeHost, UiSettings, Task> test, AppLanguage language = AppLanguage.English, bool signedIn = false, bool canUseServer = true) => Headless.Run(async () =>
	{
		var settings = new UiSettings(null) { Language = language, LocalMode = local };
		var host = new ModeHost(settings, new Animator { Instant = true }, canUseServer, (isLocal, source) =>
		{
			if (isLocal)
				return AppServices.BuildLocal(_folder, settings, services =>
				{
					services.AddSingleton(source);
					services.AddScoped<IFilePicker>(_ => _picker);
				});

			var services = AppServices.Build(new FakeBackend(), settings, services => services.AddSingleton(source));
			services.GetRequiredService<FakeAccount>().Remembered = signedIn;
			return services;
		});
		var window = Headless.Show(host, 1024, 660);
		try
		{
			await host.StartAsync();
			await Headless.SettleAsync();
			await test(window, host, settings);
		}
		finally
		{
			window.Close();
			host.Close();
		}
	});

	private static async Task StartedAsync(ModeHost host)
	{
		await Headless.SettleAsync();
		await host.Starting;
		await Headless.SettleAsync();
	}

	private static async Task NewDeckAsync(ModeHost host, string name)
	{
		var model = host.Root.Session.GetRequiredService<DecksViewModel>();
		await model.EnterAsync();
		model.NewDeck();
		model.Editing!.Name = name;
		await model.SaveDeckAsync();
		await Headless.SettleAsync();
	}

	// A button by its caption, or a tab by the name it carries as a hint.
	private static Button? Find(Window window, string caption) => window.GetVisualDescendants().OfType<Button>()
		.FirstOrDefault(button => button.IsEffectivelyVisible
			&& (Equals(ToolTip.GetTip(button), caption) || button.GetVisualDescendants().OfType<TextBlock>().Any(text => text.Text == caption)));

	private static void Press(Window window, string caption)
	{
		var button = Find(window, caption);
		Assert.NotNull(button);
		button.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
	}

	private sealed class FakePicker : IFilePicker
	{
		public string? Path { get; set; }

		public Task<string?> SaveAsync(string title, string suggestedName) => Task.FromResult(Path);

		public Task<string?> OpenAsync(string title) => Task.FromResult(Path);
	}
}
