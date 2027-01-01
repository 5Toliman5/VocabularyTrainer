using VocabularyTrainer.Ui;
using VocabularyTrainer.Presentation.Resources;
using System.Runtime.InteropServices;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.LogicalTree;
using Avalonia.VisualTree;
using Microsoft.Extensions.DependencyInjection;
using VocabularyTrainer.Presentation;
using VocabularyTrainer.Presentation.Settings;
using VocabularyTrainer.Ui.Styling;
using VocabularyTrainer.Ui.Training;
using VocabularyTrainer.Ui.Views;

namespace VocabularyTrainer.Desktop.Tests;

/// <summary>Changing the look rebuilds the screens of a running session.</summary>
public sealed class LookTests
{
	[Fact]
	public Task TrainingCard_UsesTheFaceOfEachWordsDeck() => Headless.Run(async () =>
	{
		var root = new AppRoot(Headless.Services(), new Animator { Instant = true });
		var window = Headless.Show(root, 1360, 850);
		await root.StartAsync();
		var shell = root.Session.GetRequiredService<ShellViewModel>();
		shell.SetTheme(TableTheme.Casino);
		shell.Settings.SetDeckFace(1001, CardFace.Royal);
		shell.Settings.SetDeckFace(1002, CardFace.Silver);
		shell.CardsRestyled();
		var card = new CardControl();
		var cardWindow = Headless.Show(card, 600, 400);
		card.Show(new VocabularyTrainer.Client.Core.Models.WordDto { DictionaryId = 1001, Value = "first", LanguageCode = "en" }, false);
		Assert.Contains(card.GetVisualDescendants().OfType<Image>(), image => ReferenceEquals(image.Source, Art.Load("card-face-royal")));
		card.Show(new VocabularyTrainer.Client.Core.Models.WordDto { DictionaryId = 1002, Value = "second", LanguageCode = "en" }, false);
		Assert.Contains(card.GetVisualDescendants().OfType<Image>(), image => ReferenceEquals(image.Source, Art.Load("card-face-silver")));
		cardWindow.Close();
		window.Close();
	});

	// A rebuilt page fades in from nothing, which reads as a flicker.
	[Fact]
	public Task ChoosingACardFace_KeepsTheScreen() => Headless.Run(async () =>
	{
		var root = new AppRoot(Headless.Services(), new Animator { Instant = true });
		var window = Headless.Show(root, 1360, 850);
		await root.StartAsync();
		var shell = root.Session.GetRequiredService<ShellViewModel>();
		shell.GoTo(AppPage.Appearance);
		await Headless.SettleAsync();
		var page = root.GetVisualDescendants().Single(visual => visual.GetType().Name == "AppearanceView");
		var table = root.Table;

		var royal = page.GetVisualDescendants().OfType<Button>()
			.Single(button => AutomationProperties.GetName(button) == "Royal Velvet");
		royal.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
		await Headless.SettleAsync();

		Assert.Same(page, root.GetVisualDescendants().Single(visual => visual.GetType().Name == "AppearanceView"));
		Assert.NotSame(table, root.Table);
		Assert.Contains(royal.GetVisualDescendants().OfType<TextBlock>(), text => text.Text == "✓ Royal Velvet");
		await Headless.SnapshotAsync(window, "appearance-face-chosen");
		window.Close();
		Art.CardFace = "card-face-medallions";
	});

	// A picture that does not fit the cache is sent to the video card again on every frame, and the app stutters.
	[Fact]
	public Task TheVideoMemoryCache_HoldsSeveralTables() => Headless.Run(() =>
	{
		foreach (var theme in Enum.GetValues<TableTheme>())
		{
			var size = Art.Load(Look.Of(theme).Table).PixelSize;
			// Four bytes a pixel and a third more for the mipmaps; a change of theme holds the old table and the new one.
			Assert.True(size.Width * size.Height * 4L * 4 / 3 * 3 < App.GpuCacheBytes);
		}

		return Task.CompletedTask;
	});

	// Lifting a choice must move its picture whole: not one pixel of it may change.
	[Theory]
	[InlineData(1.0)]
	[InlineData(1.25)]
	public Task HoveringOverACardFace_OnlyLiftsIt(double scaling) => Headless.Run(async () =>
	{
		var root = new AppRoot(Headless.Services(), new Animator { Instant = true });
		var window = Headless.Show(root, 1360, 1200);
		window.SetRenderScaling(scaling);
		await root.StartAsync();
		root.Session.GetRequiredService<ShellViewModel>().GoTo(AppPage.Appearance);
		await Headless.SettleAsync();
		var button = root.GetVisualDescendants().OfType<Button>()
			.Single(candidate => AutomationProperties.GetName(candidate) == "Blueprint");
		button.BringIntoView();
		await Headless.SettleAsync();
		var picture = button.GetVisualDescendants().OfType<Image>().Single();

		byte[] Pixels()
		{
			var corner = picture.TranslatePoint(default, window)!.Value;
			var area = new PixelRect((int)Math.Round(corner.X * scaling), (int)Math.Round(corner.Y * scaling),
				(int)(picture.Bounds.Width * scaling) - 2, (int)(picture.Bounds.Height * scaling) - 2);
			using var frame = window.CaptureRenderedFrame()!;
			var pixels = new byte[area.Width * area.Height * 4];
			var pinned = GCHandle.Alloc(pixels, GCHandleType.Pinned);
			frame.CopyPixels(area, pinned.AddrOfPinnedObject(), pixels.Length, area.Width * 4);
			pinned.Free();
			return pixels;
		}

		var resting = Pixels();
		var before = picture.TranslatePoint(default, window)!.Value;
		window.MouseMove(button.TranslatePoint(new Point(20, 20), window)!.Value);
		await Headless.SettleAsync();

		Assert.True(picture.TranslatePoint(default, window)!.Value.Y < before.Y);
		// A level or two is the rounding of the resampling; a picture drawn between pixels differs far more.
		Assert.InRange(resting.Zip(Pixels(), (before, after) => Math.Abs(before - after)).Max(), 0, 2);
		window.Close();
	});

	[Fact]
	public Task ADeckWithItsOwnBack_WearsItOnTheTable() => Headless.Run(async () =>
	{
		var root = new AppRoot(Headless.Services(), new Animator { Instant = true });
		var window = Headless.Show(root, 1360, 850);
		await root.StartAsync();
		var shell = root.Session.GetRequiredService<ShellViewModel>();
		var decks = root.Session.GetRequiredService<DecksViewModel>();
		var training = root.Session.GetRequiredService<TrainingViewModel>();
		shell.GoTo(AppPage.Decks);
		await Headless.SettleAsync();
		var deck = decks.Decks[0];
		decks.Select(deck.Id);
		decks.EditDeck();
		await Headless.SettleAsync();
		await Headless.SnapshotAsync(window, "deck-settings-back");
		decks.Editing!.Back = CardBack.Cube;
		await decks.SaveDeckAsync();
		shell.SetFace(CardFace.Royal);
		shell.GoTo(AppPage.Training);
		await Headless.SettleAsync();

		await training.SelectDeckAsync(deck.Id);
		await Headless.SettleAsync();
		Assert.Equal("card-back-cube", root.Table!.StackBack);
		Assert.Equal("card-back-cube", root.Table!.CardBackShown);
		Assert.Equal("card-face-royal", Art.CardFace);
		Assert.Equal(Color.Parse("#fceac0"), InkOf(root, training));
		await Headless.SnapshotAsync(window, "table-own-back-royal");

		await training.SelectDeckAsync(null);
		await Headless.SettleAsync();

		shell.SetFace(CardFace.Silver);
		await Headless.SettleAsync();
		Assert.Equal(Color.Parse("#1a2230"), InkOf(root, training));
		await Headless.SnapshotAsync(window, "table-silver");
		shell.GoTo(AppPage.Appearance);
		await Headless.SettleAsync();
		await Headless.SnapshotAsync(window, "appearance-all");
		window.Close();
		Art.CardFace = "card-face-medallions";
	});

	[Fact]
	public Task CutPaper_GivesEveryWordItsOwnPiece_OnBothSides() => Headless.Run(async () =>
	{
		var root = new AppRoot(Headless.Services(), new Animator { Instant = true });
		var window = Headless.Show(root, 1360, 850);
		await root.StartAsync();
		await Headless.SettleAsync();
		var training = root.Session.GetRequiredService<TrainingViewModel>();
		var settings = root.Session.GetRequiredService<UiSettings>();
		foreach (var deck in training.Decks)
			settings.SetDeckBack(deck.Id, CardBack.Paper);
		// A table built anew takes the backs up.
		root.Session.GetRequiredService<ShellViewModel>().SetTheme(TableTheme.Day);
		await Headless.SettleAsync();

		var first = root.Table!.CardPiece;
		await Headless.SnapshotAsync(window, "paper-word");
		await training.FlipAsync();
		await Headless.SettleAsync();
		Assert.Equal(first, root.Table.CardPiece);
		await Headless.SnapshotAsync(window, "paper-answer");

		List<Size> pieces = [first];
		for (var i = 0; i < 4; i++)
		{
			await training.DiscardAsync();
			await Headless.SettleAsync();
			pieces.Add(root.Table.CardPiece);
		}

		Assert.Equal(pieces.Count, pieces.Distinct().Count());
		Assert.All(pieces, piece => Assert.InRange(piece.Width, 0.86, 1));
		await Headless.SnapshotAsync(window, "paper-pile");

		await training.UndoAsync();
		await Headless.SettleAsync();
		Assert.Equal(pieces[^2], root.Table.CardPiece);
		window.Close();
		Look.Apply(Avalonia.Application.Current!, TableTheme.Casino);
	});

	[Fact]
	public Task EveryBack_HasItsPicturesForEveryLight() => Headless.Run(() =>
	{
		foreach (var name in Enum.GetValues<CardBack>().Select(Art.BackPicture))
		{
			foreach (var light in new[] { "", "-night", "-evening" })
			{
				Art.Load(name + light);
				foreach (var size in new[] { "full", "half", "last" })
					Art.Load(name.Replace("card-back", $"deck-{size}") + light);
			}
		}

		return Task.CompletedTask;
	});

	[Fact]
	public Task WithAllDecksMixed_EveryCardWearsTheBackOfItsDeck()=> Headless.Run(async () =>
	{
		var root = new AppRoot(Headless.Services(), new Animator { Instant = true });
		var window = Headless.Show(root, 1360, 850);
		await root.StartAsync();
		await Headless.SettleAsync();
		var training = root.Session.GetRequiredService<TrainingViewModel>();
		var settings = root.Session.GetRequiredService<UiSettings>();
		var backs = new[] { CardBack.Classic, CardBack.Midnight, CardBack.Paper, CardBack.Chess };
		foreach (var (deck, i) in training.Decks.Select((deck, i) => (deck, i)))
			settings.SetDeckBack(deck.Id, backs[i % backs.Length]);
		string Expected(int deck) => Art.BackPicture(settings.DeckBack(deck));

		List<int> thrown = [];
		for (var i = 0; i < 8; i++)
		{
			// The batch puts all cards of a deck together, so mixed piles need other decks' turns.
			Assert.Equal(Expected(training.Current!.DictionaryId), root.Table!.CardBackShown);
			thrown.Add(training.Current.DictionaryId);
			await training.DiscardAsync();
			await Headless.SettleAsync();
		}

		Assert.Equal(thrown.Select(Expected), root.Table!.PileBacks);
		Assert.Equal(Expected(training.TopDeckId!.Value), root.Table.StackBack);
		await Headless.SnapshotAsync(window, "table-mixed-backs");

		// A table built anew, as after a change of theme, keeps the backs of the pile.
		root.Session.GetRequiredService<ShellViewModel>().SetTheme(TableTheme.Chess);
		await Headless.SettleAsync();
		Assert.Equal(thrown.Select(Expected), root.Table!.PileBacks);
		await Headless.SnapshotAsync(window, "table-chess");
		window.Close();
		Look.Apply(Avalonia.Application.Current!, TableTheme.Casino);
	});

	[Fact]
	public Task TheNightTable_TurnsTheCardsGreyWhateverWasChosen() => Headless.Run(async () =>
	{
		var root = new AppRoot(Headless.Services(), new Animator { Instant = true });
		var window = Headless.Show(root, 1360, 850);
		await root.StartAsync();
		await Headless.SettleAsync();
		var shell = root.Session.GetRequiredService<ShellViewModel>();
		var training = root.Session.GetRequiredService<TrainingViewModel>();
		Assert.Equal(CardFace.Medallions, shell.Settings.Face);
		Assert.Equal("card-face-medallions", Art.CardFace);

		shell.SetTheme(TableTheme.Night);
		await Headless.SettleAsync();
		Assert.Equal("card-face-night", Art.CardFace);
		Assert.Equal("card-back-night", root.Table!.StackBack);
		Assert.Equal(Color.Parse("#c4c4c4"), InkOf(root, training));
		await Headless.SnapshotAsync(window, "table-night");
		await training.DiscardAsync();
		await training.FlipAsync();
		await Headless.SettleAsync();
		await Headless.SnapshotAsync(window, "table-night-answer");
		root.Table.ShowDeckPicker();
		await Headless.SettleAsync();
		await Headless.SnapshotAsync(window, "night-decks");
		shell.GoTo(AppPage.Appearance);
		await Headless.SettleAsync();
		await Headless.SnapshotAsync(window, "night-appearance");

		shell.GoTo(AppPage.Decks);
		await Headless.SettleAsync();
		var decks = window.GetVisualDescendants().OfType<DecksView>().Single(view => view.IsEffectivelyVisible);
		Assert.Contains(decks.GetVisualDescendants().OfType<PaperCard>(), card => card.Face == "card-face-night");

		shell.GoTo(AppPage.Words);
		await Headless.SettleAsync();
		var words = window.GetVisualDescendants().OfType<WordsView>().Single(view => view.IsEffectivelyVisible);
		Assert.Contains(words.GetVisualDescendants().OfType<PaperCard>(), card => card.Face == "card-face-night");

		shell.SetTheme(TableTheme.Casino);
		await Headless.SettleAsync();
		Assert.Equal("card-face-medallions", Art.CardFace);

		var settings = root.Session.GetRequiredService<UiSettings>();
		foreach (var deck in root.Session.GetRequiredService<TrainingViewModel>().Decks)
			settings.SetDeckBack(deck.Id, CardBack.Sheets);
		foreach (var theme in new[] { TableTheme.Typewriter, TableTheme.Day, TableTheme.Night })
		{
			shell.SetTheme(theme);
			shell.GoTo(AppPage.Training);
			await Headless.SettleAsync();
			Assert.Equal(Art.BackPicture(CardBack.Sheets), root.Table!.StackBack);
			await Headless.SnapshotAsync(window, $"sheets-{theme}");
		}

		shell.GoTo(AppPage.Appearance);
		await Headless.SettleAsync();
		await Headless.SnapshotAsync(window, "sheets-appearance");
		window.Close();
	});

	[Fact]
	public Task TheEveningTable_KeepsTheChosenFaceButMutesIt() => Headless.Run(async () =>
	{
		var root = new AppRoot(Headless.Services(), new Animator { Instant = true });
		var window = Headless.Show(root, 1360, 850);
		await root.StartAsync();
		await Headless.SettleAsync();
		var shell = root.Session.GetRequiredService<ShellViewModel>();
		var training = root.Session.GetRequiredService<TrainingViewModel>();

		shell.SetTheme(TableTheme.Evening);
		foreach (var face in Enum.GetValues<CardFace>())
		{
			Art.Load(Art.FacePicture(face) + "-evening-reverse");
			shell.SetFace(face);
			await Headless.SettleAsync();
			Assert.Equal(Art.FacePicture(face) + "-evening", Art.CardFace);
		}

		shell.SetFace(CardFace.Medallions);
		await Headless.SettleAsync();
		Assert.Equal("card-back-evening", root.Table!.StackBack);
		Assert.Equal(Color.Parse("#2b1d10"), InkOf(root, training));
		await training.DiscardAsync();
		await Headless.SettleAsync();
		await Headless.SnapshotAsync(window, "table-evening");
		shell.GoTo(AppPage.Decks);
		await Headless.SettleAsync();
		await Headless.SnapshotAsync(window, "evening-decks");
		shell.SetLanguage(AppLanguage.German);
		shell.GoTo(AppPage.Appearance);
		await Headless.SettleAsync();
		await Headless.SnapshotAsync(window, "evening-appearance");
		shell.SetLanguage(AppLanguage.English);
		shell.SetTheme(TableTheme.Casino);
		await Headless.SettleAsync();
		window.Close();
	});

	[Fact]
	public Task TheTypewriterTable_TypesOnASheetAndThrowsIntoTheBasket() => Headless.Run(async () =>
	{
		var root = new AppRoot(Headless.Services(), new Animator { Instant = true });
		var window = Headless.Show(root, 1360, 850);
		await root.StartAsync();
		await Headless.SettleAsync();
		var shell = root.Session.GetRequiredService<ShellViewModel>();
		var training = root.Session.GetRequiredService<TrainingViewModel>();

		shell.SetTheme(TableTheme.Typewriter);
		await Headless.SettleAsync();
		// The chosen face and backs are kept on this table.
		Assert.Equal("card-face-medallions", Art.CardFace);
		Assert.Equal(Art.BackPicture(CardBack.Classic), root.Table!.StackBack);
		await Headless.SnapshotAsync(window, "table-typewriter");
		var basket = root.Table.GetVisualDescendants().OfType<Button>()
			.Single(button => AutomationProperties.GetName(button) == Strings.DeleteWordButton);
		var zone = root.Table.GetVisualDescendants().OfType<Avalonia.Controls.Shapes.Ellipse>().Single();
		var overBasket = basket.TranslatePoint(new Point(basket.Bounds.Width / 2, basket.Bounds.Height / 2), window)!.Value;
		window.MouseMove(overBasket);
		await Headless.SettleAsync();
		// The lit area says where to drop a card, so it waits until one is carried.
		Assert.False(zone.IsVisible);
		await Headless.SnapshotAsync(window, "table-typewriter-basket");
		var card = new Point(680, 406);
		window.MouseDown(card, MouseButton.Left);
		window.MouseMove(new Point(card.X, card.Y + 20));
		window.MouseMove(overBasket);
		await Headless.SettleAsync();
		Assert.True(zone.IsVisible);
		await Headless.SnapshotAsync(window, "table-typewriter-basket-drag");
		window.MouseMove(card);
		window.MouseUp(card, MouseButton.Left);
		await Headless.SettleAsync();
		Assert.False(zone.IsVisible);
		await training.FlipAsync();
		await Headless.SettleAsync();
		await Headless.SnapshotAsync(window, "table-typewriter-answer");
		await training.DiscardAsync();
		await training.DiscardAsync();
		await Headless.SettleAsync();
		await Headless.SnapshotAsync(window, "table-typewriter-tray");
		shell.GoTo(AppPage.Appearance);
		await Headless.SettleAsync();
		await Headless.SnapshotAsync(window, "typewriter-appearance");

		shell.SetTheme(TableTheme.Casino);
		await Headless.SettleAsync();
		Assert.Equal("card-face-medallions", Art.CardFace);
		window.Close();
	});

	// Letters arrive one by one without anything moving, and the whole word is there at the end.
	[Fact]
	public Task TypingACard_EndsWithTheWholeWord() => Headless.Run(async () =>
	{
		var root = new AppRoot(Headless.Services(), new Animator { Instant = true });
		var window = Headless.Show(root, 1360, 850);
		await root.StartAsync();
		await Headless.SettleAsync();
		var word = root.Session.GetRequiredService<TrainingViewModel>().Current!;
		var card = new CardControl();
		card.Show(word, false);

		card.Type(1);
		var block = card.GetVisualDescendants().OfType<TextBlock>().Concat(card.GetLogicalDescendants().OfType<TextBlock>())
			.First(text => text.Inlines is { Count: 2 });
		Assert.Equal(word.Value[..1], ((Avalonia.Controls.Documents.Run)block.Inlines![0]).Text);
		card.Type(card.Letters);

		Assert.Equal(word.Value, block.Text);
		Assert.Empty(block.Inlines!);
		window.Close();
	});

	// Typing and crumpling only happen with motion on, so frames are fed by hand.
	[Fact]
	public Task WithMotion_TheSheetIsTypedAndCrumpled() => Headless.Run(async () =>
	{
		var animator = new Animator { Instant = true };
		var root = new AppRoot(Headless.Services(), animator);
		var window = Headless.Show(root, 1360, 850);
		await root.StartAsync();
		await Headless.SettleAsync();
		var training = root.Session.GetRequiredService<TrainingViewModel>();
		root.Session.GetRequiredService<ShellViewModel>().SetTheme(TableTheme.Typewriter);
		await Headless.SettleAsync();

		var pending = new List<Action<TimeSpan>>();
		var time = 0;
		animator.FrameSource = pending.Add;
		animator.Instant = false;
		async Task Frames(int count, string? snapshot = null)
		{
			for (var frame = 0; frame < count; frame++)
			{
				var due = pending.ToList();
				pending.Clear();
				due.ForEach(step => step(TimeSpan.FromMilliseconds(time += 16)));
				Dispatcher.UIThread.RunJobs();
				await Task.Yield();
			}

			if (snapshot is not null)
				await Headless.SnapshotAsync(window, snapshot);
		}

		var basket = root.Table!.GetVisualDescendants().OfType<Button>()
			.Single(button => AutomationProperties.GetName(button) == Strings.DeleteWordButton);
		var picture = root.Table.GetVisualDescendants().OfType<Image>().Single(image => image.Bounds.Width == 260 && image.Bounds.Height == 260);
		window.MouseMove(basket.TranslatePoint(new Point(basket.Bounds.Width / 2, basket.Bounds.Height / 2), window)!.Value);
		await Frames(6, "typewriter-rocking");
		Assert.NotEqual(0, ((RotateTransform)picture.RenderTransform!).Angle);
		await Frames(60);
		Assert.Equal(0, ((RotateTransform)picture.RenderTransform!).Angle, 3);
		window.MouseMove(new Point(5, 400));

		var flip = training.FlipAsync();
		await Frames(48, "typewriter-typing");
		await Frames(90);
		Assert.True(flip.IsCompletedSuccessfully);

		var crumple = root.Table!.DestroyAsync(training.Current!);
		await Frames(36, "typewriter-crumpled");
		await Frames(60);
		Assert.True(crumple.IsCompletedSuccessfully);

		animator.Instant = true;
		root.Session.GetRequiredService<ShellViewModel>().SetTheme(TableTheme.Casino);
		await Headless.SettleAsync();
		window.Close();
	});

	[Fact]
	public Task TheCardsOfADeck_AreChosenWithAnExample() => Headless.Run(async () =>
	{
		var root = new AppRoot(Headless.Services(), new Animator { Instant = true });
		var window = Headless.Show(root, 1360, 1500);
		await root.StartAsync();
		await Headless.SettleAsync();
		var shell = root.Session.GetRequiredService<ShellViewModel>();
		var training = root.Session.GetRequiredService<TrainingViewModel>();
		shell.GoTo(AppPage.Appearance);
		await Headless.SettleAsync();
		var page = root.GetVisualDescendants().Single(visual => visual.GetType().Name == "AppearanceView");
		var deck = training.Decks[1];
		var choice = page.GetVisualDescendants().OfType<ComboBox>().Single(box => AutomationProperties.GetName(box) == Strings.ChooseDeck);
		choice.SelectedIndex = 1;
		await Headless.SettleAsync();

		IEnumerable<Button> Shown(string name) => page.GetVisualDescendants().OfType<Button>()
			.Where(button => button.IsEffectivelyVisible && AutomationProperties.GetName(button) == name
				&& (name != Strings.BackChess || button.GetVisualAncestors().Any(parent => parent.GetType().Name == "CardStyleChoice")));
		async Task Press(string name)
		{
			Shown(name).Single().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
			await Headless.SettleAsync();
		}
		CardControl[] Preview() => [.. page.GetVisualDescendants().OfType<CardControl>()];

		// The example: the back, the word and the translation of the deck's own newest word.
		Assert.Equal(3, Preview().Length);
		Assert.NotEqual(Strings.PreviewSampleWord, Preview()[1].ShownText);
		Assert.True(Preview()[2].ShowsAnswer);

		await Press(Strings.BackChess);
		Assert.Equal(Art.BackPicture(CardBack.Chess), Preview()[0].Back);

		await Press(Strings.KindSheets);
		Assert.Equal(CardBack.Sheets, shell.Settings.DeckBack(deck.Id));
		Assert.Equal(Art.BackPicture(CardBack.Sheets), Preview()[0].Back);
		Assert.Contains(deck.Name, training.SheetDecks);
		// Sheets bring their own face, so neither backs nor faces are offered.
		Assert.Empty(Shown(Strings.BackChess));
		Assert.Empty(Shown(Strings.FaceRoyal));
		// The screen stays.
		Assert.Same(page, root.GetVisualDescendants().Single(visual => visual.GetType().Name == "AppearanceView"));

		await Press(Strings.KindSlips);
		Assert.Equal(CardBack.Paper, shell.Settings.DeckBack(deck.Id));
		await Press(Strings.KindPlaying);
		Assert.Equal(CardBack.Chess, shell.Settings.DeckBack(deck.Id));
		await Press(Strings.FaceRoyal);
		Assert.Equal(CardFace.Royal, shell.Settings.DeckFace(deck.Id));

		choice.SelectedIndex = 0;
		await Headless.SettleAsync();
		Assert.Single(Shown(Strings.FaceRoyal));
		await Press(Strings.FaceSilver);
		await Press(Strings.ApplyFaceToAll);
		Assert.All(training.Decks, item => Assert.Equal(CardFace.Silver, shell.Settings.DeckFace(item.Id)));
		await Headless.SnapshotAsync(window, "appearance-cards");
		await Press(Strings.KindSlips);
		await Headless.SnapshotAsync(window, "appearance-cards-slips");
		window.Close();
	});

	[Theory]
	[InlineData(AppLanguage.Russian)]
	[InlineData(AppLanguage.German)]
	[InlineData(AppLanguage.Spanish)]
	public Task TheCardsSection_FitsInACompactWindow(AppLanguage language) => Headless.Run(async () =>
	{
		var services = Headless.Services();
		services.GetRequiredService<UiSettings>().Language = language;
		var root = new AppRoot(services, new Animator { Instant = true });
		var window = Headless.Show(root, 1024, 660);
		await root.StartAsync();
		root.Session.GetRequiredService<ShellViewModel>().GoTo(AppPage.Appearance);
		await Headless.SettleAsync();
		var page = root.GetVisualDescendants().Single(visual => visual.GetType().Name == "AppearanceView");
		var heading = page.GetVisualDescendants().OfType<TextBlock>().Single(text => text.Text == Strings.FaceForPlayingCards);
		Assert.DoesNotContain(heading.TextLayout.TextLines, line => line.HasCollapsed);
		heading.BringIntoView();
		page.GetVisualDescendants().OfType<CardControl>().First().BringIntoView();
		await Headless.SettleAsync();
		await Headless.SnapshotAsync(window, $"appearance-cards-{language}");
		window.Close();
	});

	// The colour the word on the card is written in.
	private static Color InkOf(AppRoot root, TrainingViewModel training) => ((ISolidColorBrush)root.Table!.GetVisualDescendants()
		.OfType<TextBlock>().First(text => text.Text == training.Current!.Value).Foreground!).Color;

	[Fact]
	public Task EveryThemeBackAndLanguage_CanBeSwitched() => Headless.Run(async () =>
	{
		var root = new AppRoot(Headless.Services(), new Animator { Instant = true });
		var window = Headless.Show(root, 1360, 850);
		await root.StartAsync();
		var shell = root.Session.GetRequiredService<ShellViewModel>();
		await Headless.SettleAsync();

		foreach (var page in new[] { AppPage.Training, AppPage.Appearance })
		{
			shell.GoTo(page);
			await Headless.SettleAsync();
			foreach (var theme in new[] { TableTheme.Evening, TableTheme.Night, TableTheme.Day, TableTheme.Chess, TableTheme.Casino })
			{
				shell.SetTheme(theme);
				await Headless.SettleAsync();
			}

			shell.SetFace(page == AppPage.Training ? CardFace.Royal : CardFace.Blueprint);
			shell.SetLanguage(page == AppPage.Training ? AppLanguage.Russian : AppLanguage.German);
			await Headless.SettleAsync();
		}

		window.Close();
		Look.Apply(Avalonia.Application.Current!, TableTheme.Casino);
		Art.CardFace = "card-face-medallions";
	});
}
