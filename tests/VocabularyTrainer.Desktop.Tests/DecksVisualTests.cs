using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media;
using Avalonia.Automation;
using Avalonia.VisualTree;
using Microsoft.Extensions.DependencyInjection;
using System.Runtime.InteropServices;
using VocabularyTrainer.Desktop;
using VocabularyTrainer.Presentation;
using VocabularyTrainer.Presentation.Resources;
using VocabularyTrainer.Presentation.Settings;
using VocabularyTrainer.SampleData;
using VocabularyTrainer.Ui.Styling;
using VocabularyTrainer.Ui.Training;
using VocabularyTrainer.Ui.Views;

namespace VocabularyTrainer.Desktop.Tests;

public sealed class DecksVisualTests
{
	[Fact]
	public Task DeckStackMatchesTrainingPositionWhenSpaceAllows() => Headless.Run(async () =>
	{
		var root = new AppRoot(Headless.Services(), new Animator { Instant = true });
		var window = Headless.Show(root, 2048, 1104);
		await root.StartAsync();
		await Headless.SettleAsync();
		var trainingDeck = root.GetVisualDescendants().OfType<Image>().Single(item => item.Name == "TrainingDeckStack");
		var topLeft = trainingDeck.TranslatePoint(default, window)!.Value;
		var bottomRight = trainingDeck.TranslatePoint(new Point(trainingDeck.Bounds.Width, trainingDeck.Bounds.Height), window)!.Value;
		root.Session.GetRequiredService<ShellViewModel>().GoTo(AppPage.Decks);
		await Headless.SettleAsync();
		var deck = root.GetVisualDescendants().OfType<Control>().Single(item => item.Name == "DeckTableStack");
		var otherTopLeft = deck.TranslatePoint(default, window)!.Value;
		var otherBottomRight = deck.TranslatePoint(new Point(deck.Bounds.Width, deck.Bounds.Height), window)!.Value;
		await Headless.SnapshotAsync(window, "deck-stack-training-position");
		Assert.True(Point.Distance(topLeft, otherTopLeft) <= 1, $"Training: {topLeft}, decks: {otherTopLeft}");
		Assert.True(Point.Distance(bottomRight, otherBottomRight) <= 1, $"Training: {bottomRight}, decks: {otherBottomRight}");
		window.Close();
	});

	[Theory]
	[InlineData(1360, 850)]
	[InlineData(1024, 660)]
	public Task DeckSelectionIsRightOfDetailsAndTable(int width, int height) => Headless.Run(async () =>
	{
		var root = new AppRoot(Headless.Services(), new Animator { Instant = true });
		var window = Headless.Show(root, width, height);
		await root.StartAsync();
		root.Session.GetRequiredService<ShellViewModel>().GoTo(AppPage.Decks);
		await Headless.SettleAsync();
		var controls = root.GetVisualDescendants().OfType<Control>().ToArray();
		var card = controls.Single(item => item.Name == "DeckEditorCard");
		var details = controls.Single(item => item.Name == "DeckDetailsPanel");
		var list = controls.Single(item => item.Name == "DeckSelectionPanel");
		var stack = controls.Single(item => item.Name == "DeckTableStack");
		double Left(Control item) => item.TranslatePoint(default, window)!.Value.X;
		Assert.True(Left(stack) + stack.Bounds.Width <= Left(card) + 1);
		Assert.True(Left(card) + card.Bounds.Width <= Left(details) + 1);
		Assert.True(Left(details) + details.Bounds.Width <= Left(list) + 1);
		Assert.True(details.Bounds.Height < list.Bounds.Height);
		Assert.True(list.Bounds.Height >= height - ShellView.BarSpace - 2);
		Assert.True(list.Bounds.Width > details.Bounds.Width);
		Assert.InRange(Math.Abs(card.Bounds.Width / card.Bounds.Height - CardControl.CardWidth / CardControl.CardHeight), 0, 0.02);
		var model = root.Session.GetRequiredService<DecksViewModel>();
		var back = Art.BackPicture(model.BackOf(model.Selected!.Id));
		var size = model.Selected.WordCount > 6 ? "full" : model.Selected.WordCount > 1 ? "half" : "last";
		Assert.Same(Art.Load(Art.DeckPicture(size, back)), stack.GetVisualDescendants().OfType<Image>().Single().Source);
		var previous = Assert.Single(controls.OfType<ChipButton>(), button => AutomationProperties.GetName(button) == Strings.CardPrevious);
		var next = Assert.Single(controls.OfType<ChipButton>(), button => AutomationProperties.GetName(button) == Strings.CardNext);
		Assert.Contains(next.GetVisualDescendants().OfType<Image>(), image => image.RenderTransform is ScaleTransform { ScaleX: -1 });
		var hint = Assert.Single(controls.OfType<TextBlock>(), text => text.Text == Strings.CardBrowsingHint);
		double Centre(Control item) => item.TranslatePoint(new Point(item.Bounds.Width / 2, 0), window)!.Value.X;
		Assert.InRange(Math.Abs(Centre(hint) - (Centre(previous) + Centre(next)) / 2), 0, 2);
		Assert.Single(details.GetVisualDescendants().OfType<AutoCompleteBox>(), input => AutomationProperties.GetName(input) == Strings.LanguageLabel);
		Assert.Single(details.GetVisualDescendants().OfType<AutoCompleteBox>(), input => AutomationProperties.GetName(input) == Strings.TranslationLanguage);
		Assert.DoesNotContain(details.GetVisualDescendants().OfType<Button>(), button => AutomationProperties.GetName(button) == Strings.SuggestionFind);
		window.Close();
	});

	[Theory]
	[InlineData(1360, 850, TableTheme.Casino)]
	[InlineData(1024, 660, TableTheme.Casino)]
	[InlineData(1360, 850, TableTheme.Typewriter)]
	[InlineData(1024, 660, TableTheme.Typewriter)]
	public Task DecksAndTrainingUseTheSameBackgroundPosition(int width, int height, TableTheme theme) => Headless.Run(async () =>
	{
		using var services = AppServices.Build(new FakeBackend(), new UiSettings(null) { Theme = theme, Language = AppLanguage.English });
		var root = new AppRoot(services, new Animator { Instant = true });
		var window = Headless.Show(root, width, height);
		await root.StartAsync();
		await Headless.SettleAsync();
		var shell = root.Session.GetRequiredService<ShellViewModel>();
		var cloth = root.GetVisualDescendants().OfType<Image>().Single(image => image.Name == "Cloth");
		var topLeft = cloth.TranslatePoint(default, window)!.Value;
		var bottomRight = cloth.TranslatePoint(new Point(cloth.Bounds.Width, cloth.Bounds.Height), window)!.Value;
		var trainingPixels = Pixels();
		await Headless.SnapshotAsync(window, $"training-background-{theme}-{width}");

		shell.GoTo(AppPage.Decks);
		await Headless.SettleAsync();
		var backdrop = root.GetVisualDescendants().OfType<TableBackdrop>().Single();
		var background = backdrop.GetVisualDescendants().OfType<Image>().Single();
		var otherTopLeft = background.TranslatePoint(default, window)!.Value;
		var otherBottomRight = background.TranslatePoint(new Point(background.Bounds.Width, background.Bounds.Height), window)!.Value;
		await Headless.SnapshotAsync(window, $"decks-background-{theme}-{width}");

		Assert.InRange(Point.Distance(topLeft, otherTopLeft), 0, 0.1);
		Assert.InRange(Point.Distance(bottomRight, otherBottomRight), 0, 0.1);
		Assert.InRange(trainingPixels.Zip(Pixels(), (first, second) => Math.Abs(first - second)).Max(), 0, 2);
		window.Close();
		Look.Apply(Avalonia.Application.Current!, TableTheme.Casino);

		byte[] Pixels()
		{
			var area = new PixelRect(5, height - 25, 20, 20);
			using var frame = window.CaptureRenderedFrame()!;
			var pixels = new byte[area.Width * area.Height * 4];
			var pinned = GCHandle.Alloc(pixels, GCHandleType.Pinned);
			try { frame.CopyPixels(area, pinned.AddrOfPinnedObject(), pixels.Length, area.Width * 4); }
			finally { pinned.Free(); }
			return pixels;
		}
	});
}
