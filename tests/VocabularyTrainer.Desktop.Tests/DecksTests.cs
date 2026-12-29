using VocabularyTrainer.Presentation.Resources;
using Avalonia.Interactivity;
using Avalonia.Automation;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.VisualTree;
using Microsoft.Extensions.DependencyInjection;
using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.Presentation;
using VocabularyTrainer.Presentation.Settings;
using VocabularyTrainer.Ui.Styling;
using VocabularyTrainer.Ui.Training;
using VocabularyTrainer.Ui.Views;

namespace VocabularyTrainer.Desktop.Tests;

/// <summary>The decks page: the rules of a new card's lines and the flight of a saved one.</summary>
public sealed class DecksTests
{
	[Fact]
	public Task RightClick_OpensTheClickedDeckSettings() => Headless.Run(async () =>
	{
		var root = new AppRoot(Headless.Services(), new Animator { Instant = true });
		var window = Headless.Show(root, 1360, 850);
		await root.StartAsync();
		var model = root.Session.GetRequiredService<DecksViewModel>();
		root.Session.GetRequiredService<ShellViewModel>().GoTo(AppPage.Decks);
		await Headless.SettleAsync();
		var target = model.Decks.First(deck => deck.Id != model.Selected!.Id);
		var page = window.GetVisualDescendants().OfType<DecksView>().Single(view => view.IsEffectivelyVisible);
		var button = page.GetVisualDescendants().OfType<Button>().Single(item =>
			Avalonia.Automation.AutomationProperties.GetName(item) == $"{target.Name}, {DeckTiles.Cards(target.WordCount)}");
		var point = button.TranslatePoint(new Point(button.Bounds.Width / 2, button.Bounds.Height / 2), window)!.Value;
		window.MouseDown(point, MouseButton.Right);
		window.MouseUp(point, MouseButton.Right);
		await Headless.SettleAsync();

		Assert.Equal(target.Id, model.Selected!.Id);
		Assert.Equal(target.Id, model.Editing!.Id);
		Assert.NotEmpty(page.GetVisualDescendants().OfType<Modal>());
		window.Close();
	});

	[Theory]
	[InlineData("", false)]
	[InlineData("translation", true)]
	public Task Pen_OnlyWritesASecondLineWhenThereIsATranslation(string translation, bool visible) => Headless.Run(async () =>
	{
		List<Action<TimeSpan>> frames = [];
		var animator = new Animator { FrameSource = frames.Add };
		var flight = new CardFlight(new Rect(0, 0, 520, 420), new Rect(0, 0, 160, 100),
			"word", translation, "card-face-royal", CardBack.Classic, () => { }, () => { });
		var window = Headless.Show(flight, 800, 600);
		var animation = flight.RunAsync(animator);
		for (var ms = 0; ms <= 1040; ms += 20)
		{
			var pending = frames.ToArray();
			frames.Clear();
			foreach (var frame in pending)
			{
				frame(TimeSpan.FromMilliseconds(ms));
			}
		}

		var pen = Assert.Single(flight.Children.OfType<Image>());
		Assert.Equal(visible, pen.Opacity > 0.1);
		flight.Finish();
		window.Close();
		_ = animation;
		await Task.CompletedTask;
	});

	[Fact]
	public Task TheOrnamentedInputCard_KeepsFieldsInsideTheBorder() => Headless.Run(async () =>
	{
		var root = new AppRoot(Headless.Services(), new Animator { Instant = true });
		var window = Headless.Show(root, 1360, 850);
		await root.StartAsync();
		var shell = root.Session.GetRequiredService<ShellViewModel>();
		shell.SetFace(CardFace.Parchment);
		shell.GoTo(AppPage.Decks);
		await Headless.SettleAsync();
		var view = window.GetVisualDescendants().OfType<DecksView>().Single(page => page.IsEffectivelyVisible);
		var card = view.GetVisualDescendants().OfType<PaperCard>().Single();
		var input = view.GetVisualDescendants().OfType<TextBox>()
			.Single(box => Avalonia.Automation.AutomationProperties.GetName(box) == VocabularyTrainer.Presentation.Resources.Strings.WordLabel);
		var position = input.TranslatePoint(default, card)!.Value;
		Assert.True(position.X >= 50 && position.Y >= 50);
		await Headless.SnapshotAsync(window, "input-card-parchment");
		window.Close();
	});

	[Theory]
	[InlineData(CardBack.Paper)]
	[InlineData(CardBack.Sheets)]
	[InlineData(CardBack.Classic)]
	public Task TheFlyingCard_KeepsTheDecksFace(CardBack back) => Headless.Run(() =>
	{
		var flight = new CardFlight(new Rect(0, 0, 520, 420), new Rect(0, 0, 160, 100),
			"word", "translation", "card-face-royal", back, () => { }, () => { });
		var window = Headless.Show(flight, 800, 600);
		if (back == CardBack.Paper)
		{
			Assert.Equal(2, flight.GetVisualDescendants().OfType<PaperScrap>().Count());
		}
		else
		{
			var expected = back == CardBack.Sheets ? "card-face-typewriter" : "card-face-royal";
			Assert.All(flight.GetVisualDescendants().OfType<PaperCard>(), card => Assert.Equal(expected, card.Face));
			Assert.Equal(2, flight.GetVisualDescendants().OfType<PaperCard>().Count());
		}

		window.Close();
		return Task.CompletedTask;
	});

	[Fact]
	public Task TheInputCard_FollowsTheSelectedDeckWithoutLosingTheDraft() => Headless.Run(async () =>
	{
		var root = new AppRoot(Headless.Services(), new Animator { Instant = true });
		var window = Headless.Show(root, 1360, 850);
		await root.StartAsync();
		var shell = root.Session.GetRequiredService<ShellViewModel>();
		shell.SetFace(CardFace.Royal);
		shell.GoTo(AppPage.Decks);
		await Headless.SettleAsync();
		var model = root.Session.GetRequiredService<DecksViewModel>();
		var backs = root.Session.GetRequiredService<DeckBacks>();
		var first = model.Decks[0];
		var second = model.Decks[1];
		var third = model.Decks[2];
		backs.Show(first, CardBack.Classic);
		backs.Show(second, CardBack.Paper);
		backs.Show(third, CardBack.Sheets);
		model.NewWord.Value = "draft";

		model.Select(first.Id);
		await Headless.SettleAsync();
		var page = window.GetVisualDescendants().OfType<DecksView>().Single(view => view.IsEffectivelyVisible);
		Assert.Equal("card-face-royal", Assert.Single(page.GetVisualDescendants().OfType<PaperCard>()).Face);
		await Headless.SnapshotAsync(window, "input-card-royal");
		model.Select(second.Id);
		await Headless.SettleAsync();
		Assert.Single(page.GetVisualDescendants().OfType<PaperScrap>());
		Assert.Equal("draft", model.NewWord.Value);
		await Headless.SnapshotAsync(window, "input-card-paper");
		model.Select(third.Id);
		await Headless.SettleAsync();
		Assert.Equal("card-face-typewriter", Assert.Single(page.GetVisualDescendants().OfType<PaperCard>()).Face);
		Assert.Equal("draft", model.NewWord.Value);
		await Headless.SnapshotAsync(window, "input-card-sheets");
		window.Close();
	});

	[Fact]
	public Task TheAlgorithm_IsChosenInAWindowThatExplainsIt() => Headless.Run(async () =>
	{
		var services = AppServices.Build(new SampleData.FakeBackend(), new UiSettings(null) { Language = AppLanguage.English });
		var root = new AppRoot(services, new Animator { Instant = true });
		var window = Headless.Show(root, 1360, 850);
		await root.StartAsync();
		root.Session.GetRequiredService<ShellViewModel>().GoTo(AppPage.Decks);
		await Headless.SettleAsync();
		var model = root.Session.GetRequiredService<DecksViewModel>();
		model.NewDeck();
		await Headless.SettleAsync();

		Button Choice(string name) => window.GetVisualDescendants().OfType<Button>()
			.Last(button => AutomationProperties.GetName(button) == name);
		async Task Press(string name)
		{
			Choice(name).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
			await Headless.SettleAsync();
		}

		var weight = Strings.TrainingAlgorithmWeight;
		var sm2 = Strings.TrainingAlgorithmSm2;
		await Press(weight);
		await Headless.SnapshotAsync(window, "deck-algorithm-choice");
		await Press(Strings.Cancel);
		Assert.Equal(AlgorithmCodes.WeightBased, model.Editing!.Algorithm);

		await Press(weight);
		await Press(sm2);
		Assert.Equal(AlgorithmCodes.Sm2, model.Editing!.Algorithm);
		Assert.Equal(sm2, AutomationProperties.GetName(Choice(sm2)));
		await Headless.SnapshotAsync(window, "deck-algorithm-chosen");
		window.Close();
	});

	[Fact]
	public void ANewCard_TakesThreeTranslationsOneExplanationAndOneMnemonic()
	{
		var draft = new WordDraft();
		while (draft.NextKind is { } kind)
			draft.AddEntry(kind);

		Assert.Equal(
			[TranslationKind.Translation, TranslationKind.Translation, TranslationKind.Translation, TranslationKind.Explanation, TranslationKind.Mnemonic],
			draft.Entries.Select(entry => entry.Kind));
		// A line may stay what it is, but not become a kind that is full.
		Assert.Equal([TranslationKind.Explanation], draft.KindsFor(draft.Entries[3]));
		Assert.Equal([TranslationKind.Translation], draft.KindsFor(draft.Entries[0]));
	}

	[Fact]
	public void EmptyLines_AreLeftOut_AndTranslationIsOptional()
	{
		var draft = new WordDraft { Value = "bank" };
		draft.AddEntry(TranslationKind.Explanation);
		draft.Entries[1].Text = "of a river";
		Assert.Null(draft.CardProblem());

		draft.AddEntry();
		draft.Entries[2].Text = " берег ";
		Assert.Null(draft.CardProblem());
		Assert.Equal(["of a river", "берег"], draft.FilledTranslations().Select(entry => entry.Text));
	}

	[Fact]
	public Task Pinning_KeepsTheLinesAndTheirKinds() => Headless.Run(async () =>
	{
		var root = new AppRoot(Headless.Services(), new Animator { Instant = true });
		var window = Headless.Show(root, 1360, 850);
		await root.StartAsync();
		var decks = root.Session.GetRequiredService<DecksViewModel>();
		root.Session.GetRequiredService<ShellViewModel>().GoTo(AppPage.Decks);
		await Headless.SettleAsync();

		decks.NewWord.Value = "wanderlust abroad";
		decks.NewWord.Entries[0].Text = "счастливая находка";
		decks.NewWord.AddEntry(TranslationKind.Mnemonic);
		decks.NewWord.Entries[1].Text = "Serendip";
		decks.PinEntries = true;
		await Headless.SnapshotAsync(window, "decks-rows");
		await decks.AddWordAsync();

		Assert.Equal("", decks.AddError);
		Assert.Equal("", decks.NewWord.Value);
		Assert.Equal([TranslationKind.Translation, TranslationKind.Mnemonic], decks.NewWord.Entries.Select(entry => entry.Kind));
		Assert.All(decks.NewWord.Entries, entry => Assert.Equal("", entry.Text));

		decks.NewWord.Entries.RemoveAt(1);
		Assert.False(decks.PinEntries);
		window.Close();
	});

	// Windows types no character after a key press that something has handled.
	[Fact]
	public Task TheDeckWindow_LeavesTypedKeysToItsFields() => Headless.Run(async () =>
	{
		var root = new AppRoot(Headless.Services(), new Animator { Instant = true });
		var window = Headless.Show(root, 1360, 850);
		await root.StartAsync();
		var decks = root.Session.GetRequiredService<DecksViewModel>();
		root.Session.GetRequiredService<ShellViewModel>().GoTo(AppPage.Decks);
		await Headless.SettleAsync();
		decks.NewDeck();
		await Headless.SettleAsync();
		var handled = new List<bool>();
		window.AddHandler(InputElement.KeyDownEvent, (_, e) => handled.Add(e.Handled), handledEventsToo: true);

		var fields = root.GetVisualDescendants().Single(visual => visual.GetType().Name == "Modal")
			.GetVisualDescendants().OfType<TextBox>().ToList();
		foreach (var field in fields)
		{
			field.Focus();
			Headless.Tap(window, Key.A);
		}

		Assert.NotEmpty(fields);
		Assert.Equal(fields.Select(_ => false), handled);
		window.Close();
	});

	[Theory]
	[InlineData(1360, 850)]
	[InlineData(1024, 660)]
	public Task TheCard_GrowsDownwardsOnlyWhenTheLinesNoLongerFit(int width, int height) => Headless.Run(async () =>
	{
		var root = new AppRoot(Headless.Services(), new Animator { Instant = true });
		var window = Headless.Show(root, width, height);
		await root.StartAsync();
		var decks = root.Session.GetRequiredService<DecksViewModel>();
		root.Session.GetRequiredService<ShellViewModel>().GoTo(AppPage.Decks);
		await Headless.SettleAsync();
		var card = (Control)root.GetVisualDescendants().OfType<Control>().Single(control => control.GetType().Name == "PaperCard").Parent!.Parent!;
		var standard = card.Bounds.Size;

		decks.NewWord.AddEntry();
		decks.NewWord.AddEntry();
		await Headless.SettleAsync();
		Assert.Equal(standard, card.Bounds.Size);
		await Headless.SnapshotAsync(window, $"decks-three-lines-{width}");

		decks.NewWord.AddEntry(TranslationKind.Explanation);
		decks.NewWord.AddEntry(TranslationKind.Mnemonic);
		await Headless.SettleAsync();
		Assert.Equal(standard.Width, card.Bounds.Width);
		Assert.True(card.Bounds.Height > standard.Height);
		await Headless.SnapshotAsync(window, $"decks-five-lines-{width}");

		decks.NewWord.Clear();
		await Headless.SettleAsync();
		Assert.Equal(standard, card.Bounds.Size);
		window.Close();
	});

	[Theory]
	[InlineData(TableTheme.Casino)]
	[InlineData(TableTheme.Day)]
	public Task ASavedCard_IsWrittenAndFliesToItsDeck(TableTheme theme) => Headless.Run(async () =>
	{
		List<Action<TimeSpan>> waiting = [];
		var time = TimeSpan.Zero;
		var animator = new Animator { FrameSource = waiting.Add };
		var services = AppServices.Build(new SampleData.FakeBackend(), new UiSettings(null) { Language = AppLanguage.English, Theme = theme });
		var root = new AppRoot(services, animator);
		var window = Headless.Show(root, 1360, 850);
		await root.StartAsync();
		var decks = root.Session.GetRequiredService<DecksViewModel>();
		root.Session.GetRequiredService<ShellViewModel>().GoTo(AppPage.Decks);
		await PlayAsync(3000);
		var before = decks.Selected!.WordCount;

		decks.NewWord.Value = "wanderlust abroad";
		decks.NewWord.Entries[0].Text = "a happy accident";
		await decks.AddWordAsync();
		var view = root.GetVisualDescendants().Single(visual => visual.GetType().Name == "DecksView");
		bool Flying() => view.GetVisualDescendants().Any(visual => visual.GetType().Name == "CardFlight");
		Assert.True(Flying());

		foreach (var (at, name) in new[] { (600, "writing"), (600, "translating"), (340, "flying"), (400, "arriving") })
		{
			await PlayAsync(at);
			await Headless.SnapshotAsync(window, $"flight-{theme}-{name}".ToLowerInvariant());
		}

		await PlayAsync(1000);
		Assert.False(Flying());
		Assert.Equal(before + 1, decks.Selected!.WordCount);
		await Headless.SnapshotAsync(window, $"flight-{theme}-done".ToLowerInvariant());
		window.Close();
		Look.Apply(Avalonia.Application.Current!, TableTheme.Casino);

		// Frames of 20 ms, as many as the time asked for.
		async Task PlayAsync(int milliseconds)
		{
			for (var passed = 0; passed < milliseconds; passed += 20)
			{
				time += TimeSpan.FromMilliseconds(20);
				var frames = waiting.ToList();
				waiting.Clear();
				frames.ForEach(frame => frame(time));
			}

			await Headless.SettleAsync();
		}
	});
}
