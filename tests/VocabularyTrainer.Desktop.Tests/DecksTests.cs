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
	[Theory]
	[InlineData(1360, 850)]
	[InlineData(1024, 660)]
	public Task DeckEditor_OffersBothChoicesWithoutApplyToAll(int width, int height) => Headless.Run(async () =>
	{
		var root = new AppRoot(Headless.Services(), new Animator { Instant = true });
		var window = Headless.Show(root, width, height);
		await root.StartAsync();
		var shell = root.Session.GetRequiredService<ShellViewModel>();
		var decks = root.Session.GetRequiredService<DecksViewModel>();
		shell.GoTo(AppPage.Decks);
		await Headless.SettleAsync();
		decks.NewDeck();
		await Headless.SettleAsync();
		var modal = root.GetVisualDescendants().Single(visual => visual.GetType().Name == "Modal");
		var carousels = modal.GetVisualDescendants().OfType<CardCarousel>().ToArray();
		Assert.Equal(2, carousels.Length);
		Assert.Equal(12, carousels[0].GetVisualDescendants().OfType<Button>().Count(button => button.Width == 164));
		Assert.Equal(Enum.GetValues<CardFace>().Length, carousels[1].GetVisualDescendants().OfType<Button>().Count(button => button.Width == 164));
		Assert.All(carousels, carousel => Assert.All(carousel.GetVisualDescendants().OfType<Button>()
			.Where(button => button.Width == 164), button => Assert.Equal(148, button.Height)));
		var face = modal.GetVisualDescendants().OfType<Button>()
			.Single(button => AutomationProperties.GetName(button) == Strings.FaceRoyal);
		face.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
		var back = modal.GetVisualDescendants().OfType<Button>()
			.Single(button => AutomationProperties.GetName(button) == Strings.BackCube);
		back.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
		Assert.DoesNotContain(modal.GetVisualDescendants().OfType<CheckBox>(), box => Equals(box.Content, Strings.ApplyFaceToAll));
		Assert.Equal(CardFace.Royal, decks.Editor.Editing!.Face);
		Assert.Equal(CardBack.Cube, decks.Editor.Editing.Back);
		var save = modal.GetVisualDescendants().OfType<Button>().Single(button => AutomationProperties.GetName(button) == Strings.Add);
		var savePosition = save.TranslatePoint(default, window)!.Value;
		Assert.InRange(savePosition.Y + save.Bounds.Height, 0, height);
		var panel = ((Modal)modal).Child!;
		var positionInPanel = save.TranslatePoint(default, panel)!.Value;
		Assert.InRange(positionInPanel.Y + save.Bounds.Height, 0, panel.Bounds.Height);
		await Headless.SnapshotAsync(window, $"deck-card-carousels-{width}");
		var editorScroll = modal.GetVisualDescendants().OfType<ScrollViewer>()
			.Single(scroll => scroll.Extent.Height > scroll.Viewport.Height);
		editorScroll.Offset = new Vector(0, 380);
		await Headless.SettleAsync();
		await Headless.SnapshotAsync(window, $"deck-card-carousels-faces-{width}");
		window.Close();
	});

	[Fact]
	public Task CardCarousel_ShowsTheSavedChoiceWhenOpened() => Headless.Run(async () =>
	{
		var choices = Enumerable.Range(0, 7).Select(i => new Button { Width = 164, Height = 148, Content = i.ToString() }).ToArray();
		var carousel = new CardCarousel(choices, new Animator { Instant = true }, 5);
		var window = Headless.Show(carousel, 430, 200);
		await Headless.SettleAsync();
		var scroll = carousel.GetVisualDescendants().OfType<ScrollViewer>().Single();
		var selected = choices[5].TranslatePoint(default, scroll)!.Value;
		Assert.InRange(selected.X, 0, scroll.Viewport.Width - choices[5].Bounds.Width);
		Assert.True(scroll.Offset.X > 0);
		window.Close();
	});

	[Fact]
	public Task CardCarousel_WheelAnimatesWithoutChangingTheChoice() => Headless.Run(async () =>
	{
		List<Action<TimeSpan>> frames = [];
		var animator = new Animator { FrameSource = frames.Add };
		var clicks = 0;
		var choices = Enumerable.Range(0, 7).Select(i => new Button { Width = 164, Height = 148, Content = i.ToString() }).ToArray();
		foreach (var choice in choices)
		{
			choice.Click += (_, _) => clicks++;
		}
		var carousel = new CardCarousel(choices, animator, 0);
		var window = Headless.Show(carousel, 430, 200);
		await Headless.SettleAsync();
		var scroll = carousel.GetVisualDescendants().OfType<ScrollViewer>().Single();
		var point = scroll.TranslatePoint(new Point(50, 50), window)!.Value;
		window.MouseWheel(point, new Vector(0, -1), RawInputModifiers.None);
		Assert.Equal(0, scroll.Offset.X);
		Assert.NotEmpty(frames);
		for (var i = 0; i <= 7; i++)
		{
			var pending = frames.ToArray();
			frames.Clear();
			foreach (var frame in pending)
			{
				frame(TimeSpan.FromMilliseconds(i * 50));
			}
			if (i == 1) Assert.InRange(scroll.Offset.X, 1, 171);
		}

		Assert.Equal(172, scroll.Offset.X, 1);
		Assert.Equal(0, clicks);
		window.Close();
	});

	[Fact]
	public Task CardCarousel_WheelDoesNotScrollTheContainingEditor() => Headless.Run(async () =>
	{
		var choices = Enumerable.Range(0, 7).Select(i => new Button { Width = 164, Height = 148, Content = i.ToString() }).ToArray();
		var carousel = new CardCarousel(choices, new Animator { Instant = true }, 0);
		var body = new StackPanel { Children = { carousel, new Border { Height = 700 } } };
		var editor = new ScrollViewer { Content = body, Height = 180 };
		var window = Headless.Show(editor, 430, 200);
		await Headless.SettleAsync();
		var scroll = carousel.GetVisualDescendants().OfType<ScrollViewer>().Single();
		var point = scroll.TranslatePoint(new Point(80, 80), window)!.Value;
		window.MouseWheel(point, new Vector(0, -1), RawInputModifiers.None);
		Assert.Equal(172, scroll.Offset.X, 1);
		Assert.Equal(0, editor.Offset.Y);
		for (var i = 0; i < 10; i++)
		{
			window.MouseWheel(point, new Vector(0, -1), RawInputModifiers.None);
		}
		Assert.Equal(0, editor.Offset.Y);
		window.Close();
	});

	[Fact]
	public Task CardCarousel_DragMovesWithoutSelectingAndClickStillSelects() => Headless.Run(async () =>
	{
		var clicks = 0;
		var choices = Enumerable.Range(0, 7).Select(i => new Button { Width = 164, Height = 148, Content = i.ToString() }).ToArray();
		foreach (var choice in choices)
		{
			choice.Click += (_, _) => clicks++;
		}
		var carousel = new CardCarousel(choices, new Animator { Instant = true }, 0);
		var window = Headless.Show(carousel, 430, 200);
		await Headless.SettleAsync();
		var scroll = carousel.GetVisualDescendants().OfType<ScrollViewer>().Single();
		var start = scroll.TranslatePoint(new Point(260, 70), window)!.Value;
		var end = scroll.TranslatePoint(new Point(75, 70), window)!.Value;
		window.MouseDown(start, MouseButton.Left);
		window.MouseMove(end, RawInputModifiers.LeftMouseButton);
		window.MouseUp(end, MouseButton.Left);
		Assert.Equal(172, scroll.Offset.X, 1);
		Assert.Equal(0, clicks);
		window.MouseDown(end, MouseButton.Left);
		window.MouseMove(start, RawInputModifiers.LeftMouseButton);
		window.MouseUp(start, MouseButton.Left);
		Assert.Equal(0, scroll.Offset.X, 1);
		Assert.Equal(0, clicks);
		window.MouseDown(end, MouseButton.Left);
		window.MouseUp(end, MouseButton.Left);
		Assert.Equal(1, clicks);
		window.Close();
	});

	[Fact]
	public Task InputCard_UsesTheSelectedDecksFace() => Headless.Run(async () =>
	{
		var root = new AppRoot(Headless.Services(), new Animator { Instant = true });
		var window = Headless.Show(root, 1360, 850);
		await root.StartAsync();
		var shell = root.Session.GetRequiredService<ShellViewModel>();
		var decks = root.Session.GetRequiredService<DecksViewModel>();
		shell.GoTo(AppPage.Decks);
		await Headless.SettleAsync();
		var first = decks.Decks[0].Id;
		var second = decks.Decks[1].Id;
		shell.Settings.SetDeckFace(first, CardFace.Royal);
		shell.Settings.SetDeckFace(second, CardFace.Silver);
		decks.Select(second);
		decks.Select(first);
		await Headless.SettleAsync();
		var page = window.GetVisualDescendants().OfType<DecksView>().Single(view => view.IsEffectivelyVisible);
		Assert.Equal("card-face-royal", Assert.Single(page.GetVisualDescendants().OfType<PaperCard>()).Face);
		decks.Select(second);
		await Headless.SettleAsync();
		Assert.Equal("card-face-silver", Assert.Single(page.GetVisualDescendants().OfType<PaperCard>()).Face);
		window.Close();
	});

	[Fact]
	public Task DeckFace_IsSavedForTheEditedDeck() => Headless.Run(async () =>
	{
		var root = new AppRoot(Headless.Services(), new Animator { Instant = true });
		var window = Headless.Show(root, 1360, 850);
		await root.StartAsync();
		var shell = root.Session.GetRequiredService<ShellViewModel>();
		var decks = root.Session.GetRequiredService<DecksViewModel>();
		shell.GoTo(AppPage.Decks);
		await Headless.SettleAsync();
		var first = decks.Decks[0].Id;
		var second = decks.Decks[1].Id;
		decks.Select(first);
		decks.EditDeck();
		decks.Editor.Editing!.Face = CardFace.Royal;
		Assert.Equal(CardFace.Medallions, shell.Settings.DeckFace(first));
		await decks.Editor.SaveAsync();
		Assert.Equal(CardFace.Royal, shell.Settings.DeckFace(first));
		Assert.Equal(CardFace.Medallions, shell.Settings.DeckFace(second));
		decks.NewDeck();
		decks.Editor.Editing!.Name = "Face test";
		decks.Editor.Editing.Face = CardFace.Silver;
		await decks.Editor.SaveAsync();
		Assert.Equal(CardFace.Silver, shell.Settings.DeckFace(decks.Selected!.Id));
		decks.Select(second);
		decks.EditDeck();
		decks.Editor.Editing!.Face = CardFace.Blueprint;
		await decks.Editor.SaveAsync();
		Assert.Equal(CardFace.Blueprint, shell.Settings.DeckFace(second));
		Assert.Equal(CardFace.Royal, shell.Settings.DeckFace(first));
		window.Close();
	});

	[Fact]
	public Task DeckSettingsCloseFromBackdropAndCross() => Headless.Run(async () =>
	{
		var root = new AppRoot(Headless.Services(), new Animator { Instant = true });
		var window = Headless.Show(root, 1360, 850);
		await root.StartAsync();
		root.Session.GetRequiredService<ShellViewModel>().GoTo(AppPage.Decks);
		await Headless.SettleAsync();
		var model = root.Session.GetRequiredService<DecksViewModel>();
		model.EditDeck();
		await Headless.SettleAsync();
		Assert.NotNull(model.Editor.Editing);
		await Headless.SnapshotAsync(window, "deck-settings-expanded");
		window.MouseDown(new Point(5, 200), MouseButton.Left);
		window.MouseUp(new Point(5, 200), MouseButton.Left);
		await Headless.SettleAsync();
		Assert.Null(model.Editor.Editing);
		model.EditDeck();
		await Headless.SettleAsync();
		var modal = Assert.Single(window.GetVisualDescendants().OfType<Modal>());
		var close = modal.GetVisualDescendants().OfType<Button>().Single(button =>
			Avalonia.Automation.AutomationProperties.GetName(button) == Strings.TrainingHelpClose);
		close.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
		await Headless.SettleAsync();
		Assert.Null(model.Editor.Editing);
		window.Close();
	});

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
		Assert.Equal(target.Id, model.Editor.Editing!.Id);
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
		model.Cards.NewWord.Value = "draft";

		model.Select(first.Id);
		await Headless.SettleAsync();
		var page = window.GetVisualDescendants().OfType<DecksView>().Single(view => view.IsEffectivelyVisible);
		Assert.Equal("card-face-royal", Assert.Single(page.GetVisualDescendants().OfType<PaperCard>()).Face);
		await Headless.SnapshotAsync(window, "input-card-royal");
		model.Select(second.Id);
		await Headless.SettleAsync();
		Assert.Single(page.GetVisualDescendants().OfType<PaperScrap>());
		Assert.Equal("draft", model.Cards.NewWord.Value);
		await Headless.SnapshotAsync(window, "input-card-paper");
		model.Select(third.Id);
		await Headless.SettleAsync();
		Assert.Equal("card-face-typewriter", Assert.Single(page.GetVisualDescendants().OfType<PaperCard>()).Face);
		Assert.Equal("draft", model.Cards.NewWord.Value);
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
		var fsrs = Strings.TrainingAlgorithmFsrs;
		await Press(weight);
		await Headless.SnapshotAsync(window, "deck-algorithm-choice");
		await Press(Strings.Cancel);
		Assert.Equal(AlgorithmCodes.WeightBased, model.Editor.Editing!.Algorithm);

		await Press(weight);
		await Press(fsrs);
		Assert.Equal(AlgorithmCodes.Fsrs, model.Editor.Editing!.Algorithm);
		Assert.Equal(fsrs, AutomationProperties.GetName(Choice(fsrs)));
		await Headless.SnapshotAsync(window, "deck-algorithm-chosen");

		var leitner = Strings.TrainingAlgorithmLeitner;
		await Press(fsrs);
		await Headless.SnapshotAsync(window, "deck-algorithm-leitner-choice");
		await Press(leitner);
		Assert.Equal(AlgorithmCodes.Leitner, model.Editor.Editing!.Algorithm);
		await Headless.SnapshotAsync(window, "deck-algorithm-leitner-chosen");
		window.Close();
	});

	[Fact]
	public void ANewCard_AllowsMoreTranslationsAndPreservesOtherKinds()
	{
		var draft = new WordDraft();
		for (var i = 0; i < 4; i++) draft.AddEntry();
		draft.AddEntry(TranslationKind.Explanation);
		draft.AddEntry(TranslationKind.Mnemonic);
		Assert.Equal(5, draft.Entries.Count(entry => entry.Kind == TranslationKind.Translation));
		Assert.Equal(TranslationKind.Translation, draft.NextKind);
		Assert.Contains(TranslationKind.Explanation, draft.KindsFor(draft.Entries[5]));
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

		decks.Cards.NewWord.Value = "wanderlust abroad";
		decks.Cards.NewWord.Entries[0].Text = "счастливая находка";
		decks.Cards.NewWord.AddEntry(TranslationKind.Mnemonic);
		decks.Cards.NewWord.Entries[1].Text = "Serendip";
		decks.Cards.PinEntries = true;
		await Headless.SnapshotAsync(window, "decks-rows");
		await decks.Cards.AddAsync();

		Assert.Equal("", decks.Cards.AddError);
		Assert.Equal("", decks.Cards.NewWord.Value);
		Assert.Equal([TranslationKind.Translation, TranslationKind.Mnemonic], decks.Cards.NewWord.Entries.Select(entry => entry.Kind));
		Assert.All(decks.Cards.NewWord.Entries, entry => Assert.Equal("", entry.Text));

		decks.Cards.NewWord.Entries.RemoveAt(1);
		Assert.False(decks.Cards.PinEntries);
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
	public Task TheCard_StaysTheSameSizeWhenLinesAreAdded(int width, int height) => Headless.Run(async () =>
	{
		var root = new AppRoot(Headless.Services(), new Animator { Instant = true });
		var window = Headless.Show(root, width, height);
		await root.StartAsync();
		var decks = root.Session.GetRequiredService<DecksViewModel>();
		root.Session.GetRequiredService<ShellViewModel>().GoTo(AppPage.Decks);
		await Headless.SettleAsync();
		var card = (Control)root.GetVisualDescendants().OfType<Control>().Single(control => control.GetType().Name == "PaperCard").Parent!.Parent!;
		var standard = card.Bounds.Size;

		decks.Cards.NewWord.AddEntry();
		decks.Cards.NewWord.AddEntry();
		await Headless.SettleAsync();
		Assert.Equal(standard, card.Bounds.Size);
		await Headless.SnapshotAsync(window, $"decks-three-lines-{width}");

		decks.Cards.NewWord.AddEntry(TranslationKind.Explanation);
		decks.Cards.NewWord.AddEntry(TranslationKind.Mnemonic);
		await Headless.SettleAsync();
		Assert.Equal(standard, card.Bounds.Size);
		await Headless.SnapshotAsync(window, $"decks-five-lines-{width}");

		decks.Cards.NewWord.Clear();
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

		decks.Cards.NewWord.Value = "wanderlust abroad";
		decks.Cards.NewWord.Entries[0].Text = "a happy accident";
		await decks.Cards.AddAsync();
		var view = root.GetVisualDescendants().Single(visual => visual.GetType().Name == "DecksView");
		bool Flying() => view.GetVisualDescendants().Any(visual => visual.GetType().Name == "DeckCardMotion");
		Assert.True(Flying());
		var motion = view.GetVisualDescendants().OfType<DeckCardMotion>().Single();
		Assert.True(Assert.Single(motion.GetVisualDescendants().OfType<CardControl>()).HasEditorFace);
		await PlayAsync(200);
		await Headless.SnapshotAsync(window, $"editor-send-{theme}".ToLowerInvariant());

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
