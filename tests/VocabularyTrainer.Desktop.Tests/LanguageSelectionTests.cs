using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.VisualTree;

using Microsoft.Extensions.DependencyInjection;
using VocabularyTrainer.Desktop;
using VocabularyTrainer.Presentation;
using VocabularyTrainer.Presentation.Resources;
using VocabularyTrainer.Presentation.Settings;
using VocabularyTrainer.SampleData;
using VocabularyTrainer.Ui.Training;
using VocabularyTrainer.Ui.Views;

namespace VocabularyTrainer.Desktop.Tests;

public sealed class LanguageSelectionTests
{
	[Theory]
	[InlineData("native")]
	[InlineData("default")]
	[InlineData("deck")]
	[InlineData("translation")]
	public Task LanguageCanBeSelectedByMouse(string kind) => Headless.Run(async () =>
	{
		var path = Path.Combine(Path.GetTempPath(), $"vt-language-{Guid.NewGuid():N}.json");
		var settings = new UiSettings(path) { Language = AppLanguage.English };
		var services = AppServices.Build(new FakeBackend(), settings);
		var root = new AppRoot(services, new Animator { Instant = true });
		var window = Headless.Show(root, 1360, 850);
		try
		{
			await root.StartAsync();
			var shell = root.Session.GetRequiredService<ShellViewModel>();
			var decks = root.Session.GetRequiredService<DecksViewModel>();
			var inDeck = kind is "deck" or "translation";
			shell.GoTo(inDeck ? AppPage.Decks : AppPage.Account);
			await Headless.SettleAsync();
			if (inDeck)
			{
				decks.NewDeck();
				await Headless.SettleAsync();
			}

			var label = kind switch
			{
				"native" => Strings.NativeLanguage,
				"default" => Strings.DefaultDeckLanguage,
				"deck" => Strings.LanguageLabel,
				_ => Strings.TranslationLanguage,
			};
			var surface = inDeck ? root.GetVisualDescendants().OfType<Modal>().Single() : (Visual)window;
			var field = surface.GetVisualDescendants().OfType<AutoCompleteBox>()
				.Single(box => box.IsEffectivelyVisible && AutomationProperties.GetName(box) == label);
			field.Focus();
			field.Text = "Russ";
			field.IsDropDownOpen = true;
			await Headless.SettleAsync();
			Assert.True(field.IsDropDownOpen);
			var popup = Assert.Single(field.GetVisualDescendants().OfType<Popup>());
			var list = Assert.Single(popup.Child!.GetVisualDescendants().OfType<ListBox>());
			var choice = LanguageChoice.All().First(item => item.Code == "ru");
			var item = Assert.IsAssignableFrom<Control>(list.ContainerFromItem(choice));
			var top = TopLevel.GetTopLevel(item)!;
			var point = item.TranslatePoint(new Point(item.Bounds.Width / 2, item.Bounds.Height / 2), top)!.Value;
			top.MouseDown(point, MouseButton.Left);
			top.MouseUp(point, MouseButton.Left);
			await Headless.SettleAsync();

			var selected = kind switch
			{
				"native" => settings.NativeLanguage,
				"default" => settings.DefaultDeckLanguage,
				"deck" => decks.Editor.Editing!.Language,
				_ => decks.Editor.Editing!.TranslationLanguage,
			};
			Assert.Equal("ru", selected);
			Assert.Equal(choice.Name, field.Text);
			if (kind == "native") Assert.Equal("ru", new UiSettings(path).NativeLanguage);
			if (kind == "default") Assert.Equal("ru", new UiSettings(path).DefaultDeckLanguage);
		}
		finally
		{
			window.Close();
			services.Dispose();
			File.Delete(path);
		}
	});

	[Fact]
	public void LanguageChoicesAreModernAndPreserveRegionalOptions()
	{
		var codes = LanguageChoice.All().Select(choice => choice.Code).ToHashSet(StringComparer.OrdinalIgnoreCase);
		Assert.Contains("ru", codes);
		Assert.Contains("zh", codes);
		Assert.Contains("en-US", codes);
		Assert.Contains("en-GB", codes);
		Assert.Contains("es-ES", codes);
		Assert.DoesNotContain("prg", codes);
		Assert.DoesNotContain("eo", codes);
	}

	[Fact]
	public void LegacyDeckLanguageIsNotChangedByOpeningDraft()
	{
		var deck = new VocabularyTrainer.Client.Core.Models.DeckDto(1, "Old", "prg", "WeightBased", TranslationLanguageCode: "eo");
		var draft = new DeckDraft(deck);
		Assert.Equal("prg", draft.Language);
		Assert.Equal("eo", draft.TranslationLanguage);
		Assert.False(draft.Changed);
	}
}
