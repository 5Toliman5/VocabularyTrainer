using System.Collections;
using System.Globalization;
using System.Resources;
using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Microsoft.Extensions.DependencyInjection;
using VocabularyTrainer.Presentation;
using VocabularyTrainer.Presentation.Resources;
using VocabularyTrainer.Presentation.Settings;
using VocabularyTrainer.Ui.Training;
using VocabularyTrainer.Ui.Views;

namespace VocabularyTrainer.Desktop.Tests;

public partial class LanguageTests
{
	[Theory]
	[InlineData("ru")]
	[InlineData("de")]
	[InlineData("es")]
	public void Translation_HasTheSameKeysAndPlaceholders(string culture)
	{
		var manager = new ResourceManager("VocabularyTrainer.Presentation.Resources.Strings", typeof(Strings).Assembly);
		var english = Read(manager, CultureInfo.InvariantCulture);
		var translated = Read(manager, CultureInfo.GetCultureInfo(culture));

		Assert.Equal(english.Keys.Order(), translated.Keys.Order());
		foreach (var (key, value) in english)
		{
			Assert.False(string.IsNullOrWhiteSpace(translated[key]), key);
			Assert.Equal(Placeholders(value), Placeholders(translated[key]));
		}
	}

	// Chosen in the list, as a person does: the language has to outlive the handler that set it.
	[Fact]
	public Task ChoosingALanguageOnAppearance_TranslatesTheAppAndStays() => Headless.Run(async () =>
	{
		var root = new AppRoot(Headless.Services(), new Animator { Instant = true });
		var window = Headless.Show(root, 1360, 850);
		await root.StartAsync();
		await Headless.SettleAsync();
		var shell = root.Session.GetRequiredService<ShellViewModel>();
		shell.GoTo(AppPage.Appearance);
		await Headless.SettleAsync();

		foreach (var (language, culture, training) in new[]
		{
			(AppLanguage.Spanish, "es-ES", "Estudio"),
			(AppLanguage.German, "de-DE", "Training"),
			(AppLanguage.Russian, "ru-RU", "Тренировка"),
			(AppLanguage.English, "en-US", "Training"),
		})
		{
			var list = root.GetVisualDescendants().OfType<ComboBox>().Single(box => box.ItemsSource is AppLanguage[]);
			list.SelectedItem = language;
			await Headless.SettleAsync();

			// Read in a later operation of the dispatcher, where dialogs and pages get their texts.
			var later = await Dispatcher.UIThread.InvokeAsync(() => (CultureInfo.CurrentUICulture.Name, Strings.TrainingPage), DispatcherPriority.Background);
			Assert.Equal(language, shell.Settings.Language);
			Assert.Equal((culture, training), later);
			if (language == AppLanguage.Spanish)
				await Headless.SnapshotAsync(window, "appearance-spanish");
		}

		window.Close();
	});

	[Fact]
	public Task ATextCutShort_ShowsItselfWholeOnHover() => Headless.Run(async () =>
	{
		var cut = Widgets.Text("Настройки колоды и ещё много слов", 15);
		var whole = Widgets.Text("OK", 15);
		var button = Widgets.Tip(Widgets.Button(cut, () => { }, ButtonKind.Secondary, "cut"), "Hint of the button");
		button.Width = 120;
		var window = Headless.Show(Widgets.Column(10, button, whole), 400, 200);
		await Headless.SettleAsync();

		window.MouseMove(Middle(cut, window));
		await Headless.SettleAsync();
		Assert.True(ToolTip.GetIsOpen(cut));
		Assert.Equal("Настройки колоды и ещё много слов\n\nHint of the button", ToolTip.GetTip(cut));

		window.MouseMove(Middle(whole, window));
		await Headless.SettleAsync();
		Assert.Null(ToolTip.GetTip(whole));

		// Once there is room again, only the button keeps its hint.
		button.Width = 380;
		window.MouseMove(new Point(390, 190));
		await Headless.SettleAsync();
		window.MouseMove(Middle(cut, window));
		await Headless.SettleAsync();
		Assert.Null(ToolTip.GetTip(cut));
		window.Close();
	});

	// The narrowest window, where the long words are cut: each cut text has to be reachable by the pointer.
	[Theory]
	[InlineData(AppLanguage.English)]
	[InlineData(AppLanguage.Russian)]
	[InlineData(AppLanguage.German)]
	[InlineData(AppLanguage.Spanish)]
	public Task EveryCutText_OnEveryPage_CanBeReadOnHover(AppLanguage language) => Headless.Run(async () =>
	{
		var services = AppServices.Build(new SampleData.FakeBackend(), new UiSettings(null) { Language = language, Theme = TableTheme.Day });
		var root = new AppRoot(services, new Animator { Instant = true });
		var window = Headless.Show(root, 1024, 660);
		await root.StartAsync();
		await Headless.SettleAsync();
		var shell = root.Session.GetRequiredService<ShellViewModel>();
		var unreachable = new List<string>();

		foreach (var page in Enum.GetValues<AppPage>())
		{
			shell.GoTo(page);
			await Headless.SettleAsync();
			// The table keeps an unseen line for screen readers, one pixel wide.
			var cut = root.GetVisualDescendants().OfType<TextBlock>()
				.Where(text => text.IsEffectivelyVisible && text.Bounds.Width > 1
					&& text.TextLayout.TextLines.Any(line => line.HasCollapsed || line.Width > text.Bounds.Width + 1))
				.ToList();
			foreach (var text in cut)
			{
				var at = text.TranslatePoint(new Point(text.Bounds.Width / 2, text.Bounds.Height / 2), window)!.Value;
				// What lies outside the window is reached by scrolling first.
				if (!new Rect(window.ClientSize).Contains(at))
					continue;

				window.MouseMove(at);
				Dispatcher.UIThread.RunJobs();
				if (ToolTip.GetTip(text) is not string tip || !tip.StartsWith(text.Text ?? "", StringComparison.Ordinal))
					unreachable.Add($"{page}: {text.Text}");
			}
		}

		Assert.Empty(unreachable);
		window.Close();
	});

	[Theory]
	[InlineData(AppLanguage.English)]
	[InlineData(AppLanguage.Russian)]
	[InlineData(AppLanguage.German)]
	[InlineData(AppLanguage.Spanish)]
	public Task TheTilesOfAppearance_AreOfOneHeight_AndHoldTheirText(AppLanguage language) => Headless.Run(async () =>
	{
		var services = AppServices.Build(new SampleData.FakeBackend(), new UiSettings(null) { Language = language });
		var root = new AppRoot(services, new Animator { Instant = true });
		var window = Headless.Show(root, 1024, 660);
		await root.StartAsync();
		await Headless.SettleAsync();
		root.Session.GetRequiredService<ShellViewModel>().GoTo(AppPage.Appearance);
		await Headless.SettleAsync();

		var tiles = root.GetVisualDescendants().OfType<Button>()
			.Where(button => button.Content is StackPanel { Children: [Border, TextBlock, TextBlock] })
			.ToList();

		Assert.True(tiles.Count >= 11);
		Assert.Single(tiles.Select(tile => tile.Bounds.Height).Distinct());
		Assert.All(tiles, tile => Assert.True(
			((Control)tile.Content!).DesiredSize.Height + tile.Padding.Top + tile.Padding.Bottom + tile.BorderThickness.Top * 2 <= tile.Bounds.Height,
			((TextBlock)((StackPanel)tile.Content!).Children[1]).Text));

		// The card backs below: one height too, with the longest name inside.
		var backs = root.GetVisualDescendants().OfType<Button>()
			.Where(button => button.Content is StackPanel { Orientation: Avalonia.Layout.Orientation.Vertical, Children: [Image, TextBlock] })
			.ToList();

		// Every back of playing cards; slips and sheets are kinds of card, offered above them.
		Assert.Equal(Enum.GetValues<CardBack>().Length - 2, backs.Count);
		Assert.Single(backs.Select(tile => tile.Bounds.Height).Distinct());
		Assert.All(backs, tile => Assert.True(
			((Control)tile.Content!).DesiredSize.Height + tile.Padding.Top + tile.Padding.Bottom + tile.BorderThickness.Top * 2 <= tile.Bounds.Height,
			((TextBlock)((StackPanel)tile.Content!).Children[1]).Text));
		window.Close();
	});

	private static Point Middle(Control control, Window window) =>
		control.TranslatePoint(new Point(control.Bounds.Width / 2, control.Bounds.Height / 2), window)!.Value;

	private static Dictionary<string, string> Read(ResourceManager manager, CultureInfo culture)
	{
		var set = manager.GetResourceSet(culture, createIfNotExists: true, tryParents: false);
		Assert.NotNull(set);
		return set.Cast<DictionaryEntry>().ToDictionary(entry => (string)entry.Key, entry => (string)entry.Value!);
	}

	private static IEnumerable<string> Placeholders(string value) =>
		Placeholder().Matches(value).Select(match => match.Value).Distinct().Order();

	[GeneratedRegex(@"\{\d+[^}]*\}")]
	private static partial Regex Placeholder();
}
