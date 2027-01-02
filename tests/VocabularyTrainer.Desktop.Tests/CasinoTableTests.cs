using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Microsoft.Extensions.DependencyInjection;
using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.Client.Core.Pronunciation;
using Common.Wrappers;
using VocabularyTrainer.Presentation;
using VocabularyTrainer.Presentation.Resources;
using VocabularyTrainer.Ui.Training;
using VocabularyTrainer.Ui.Views;

namespace VocabularyTrainer.Desktop.Tests;

public sealed class CasinoTableTests
{
	[Fact]
	public Task SpeakerClicksDoNotFlipOrDragTheCard() => Headless.Run(async () =>
	{
		var services = Headless.Services().CreateScope().ServiceProvider;
		var model = services.GetRequiredService<TrainingViewModel>();
		var sound = new CardAudio();
		using var player = new PronunciationPlayer(new CardAudioClient(), sound);
		var table = new CasinoTable(model, new Animator { Instant = true }, player);
		var window = Headless.Show(table);
		await model.EnterAsync();
		table.FocusTable();
		await Headless.SettleAsync();
		var card = table.GetVisualDescendants().OfType<CardControl>().First(item => item.IsVisible);
		var buttons = card.GetVisualDescendants().OfType<Button>().ToArray();
		Assert.True(buttons[0].IsVisible);
		var originalWord = model.Current!.Id;
		var point = buttons[0].TranslatePoint(new Point(buttons[0].Bounds.Width / 2, buttons[0].Bounds.Height / 2), window)!.Value;
		window.MouseDown(point, MouseButton.Left);
		window.MouseUp(point, MouseButton.Left);
		Assert.Equal(PronunciationPlayback.Playing, player.State);
		Assert.Equal(originalWord, model.Current!.Id);
		Assert.False(model.AnswerSide);
		window.MouseDown(point, MouseButton.Left);
		window.MouseUp(point, MouseButton.Left);
		Assert.Equal(PronunciationPlayback.Paused, player.State);
		Assert.True(buttons[1].IsVisible);
		window.Close();
	});

	private sealed class CardAudioClient : IPronunciationClient
	{
		public Task<Result<byte[]>> GetAsync(int wordId, CancellationToken cancellationToken = default) => Task.FromResult(Result<byte[]>.Success([1]));
	}

	private sealed class CardAudio : IPronunciationAudio
	{
		public bool IsPlaying { get; private set; }
		public void Play(byte[] audio) => IsPlaying = true;
		public void Pause() => IsPlaying = false;
		public void Resume() => IsPlaying = true;
		public void Stop() => IsPlaying = false;
	}

	[Fact]
	public Task PronunciationControlsFollowPlaybackState() => Headless.Run(async () =>
	{
		var card = new CardControl { Pose = new Pose(300, 220, 0, 1) };
		var window = Headless.Show(new Canvas { Children = { card } }, 600, 440);
		card.Show(new WordDto { Value = "book", LanguageCode = "en" }, false);
		var buttons = card.GetVisualDescendants().OfType<Button>().ToArray();
		Assert.Equal(2, buttons.Length);
		card.ShowPronunciation(PronunciationPlayback.Unavailable);
		Assert.All(buttons, button => Assert.False(button.IsVisible));
		card.ShowPronunciation(PronunciationPlayback.Ready);
		await Headless.SettleAsync();
		Assert.True(buttons[0].IsVisible);
		Assert.False(buttons[1].IsVisible);
		var clicked = false;
		card.SpeakerClicked += () => clicked = true;
		var point = buttons[0].TranslatePoint(new Point(buttons[0].Bounds.Width / 2, buttons[0].Bounds.Height / 2), window)!.Value;
		window.MouseDown(point, MouseButton.Left);
		window.MouseUp(point, MouseButton.Left);
		Assert.True(clicked);
		await Headless.SnapshotAsync(window, "card-pronunciation-ready");
		card.ShowPronunciation(PronunciationPlayback.Paused);
		Assert.All(buttons, button => Assert.True(button.IsVisible));
		await Headless.SnapshotAsync(window, "card-pronunciation-paused");
		window.Close();
	});

	// The table alone in a window of its own size, on the first deck, with motion off.
	// A maximized window, an ultrawide one and a tall one: no strip of the page behind may show round the table.
	[Theory]
	[InlineData(1440, 900)]
	[InlineData(2000, 1060)]
	[InlineData(2560, 1000)]
	[InlineData(1000, 1100)]
	public Task Cloth_CoversTheWindowOfAnyShape(int width, int height) => OnTable(async (window, table, _, _) =>
	{
		window.Width = width;
		window.Height = height;
		await Headless.SettleAsync();

		var cloth = table.GetVisualDescendants().OfType<Image>().Single(image => image.Name == "Cloth");
		var covered = new Rect(cloth.Bounds.Size).TransformToAABB(cloth.TransformToVisual(table)!.Value);
		Assert.True(covered.Contains(new Rect(table.Bounds.Size)), $"cloth {covered}, table {table.Bounds.Size}");
		await Headless.SnapshotAsync(window, $"table-cloth-{width}x{height}");
	});

	private static Task OnTable(Func<Window, CasinoTable, TrainingViewModel, DialogHost, Task> test, int deck = 1) => Headless.Run(async () =>
	{
		var services = Headless.Services().CreateScope().ServiceProvider;
		var model = services.GetRequiredService<TrainingViewModel>();
		var dialogs = services.GetRequiredService<DialogHost>();
		var table = new CasinoTable(model, new Animator { Instant = true });
		var window = Headless.Show(new Panel { Children = { table, dialogs } });
		await model.EnterAsync();
		await model.SelectDeckAsync(deck);
		table.FocusTable();
		Dispatcher.UIThread.RunJobs();

		await test(window, table, model, dialogs);
		window.Close();
	});

	[Fact]
	public Task Start_ShowsWordAndNoPile() => OnTable(async (window, table, model, _) =>
	{
		Assert.Equal(model.Current!.Value, table.CardText);
		Assert.False(table.PileVisible);
		await Headless.SnapshotAsync(window, "table-start");
	});

	[Fact]
	public Task Up_ShowsTheAnswerAndTheGrades() => OnTable(async (window, table, model, _) =>
	{
		Headless.Tap(window, Key.Up);

		Assert.NotEqual(model.Current!.Value, table.CardText);
		await Headless.SnapshotAsync(window, "table-answer");
	}, deck: 2);

	[Fact]
	public Task Right_ThenLeft_MovesCardToPileAndBack() => OnTable((window, table, model, _) =>
	{
		var first = model.Current!.Id;
		Headless.Tap(window, Key.Right);
		Assert.True(table.PileVisible);

		Headless.Tap(window, Key.Left);
		Assert.False(table.PileVisible);
		Assert.Equal(first, model.Current!.Id);
		return Task.CompletedTask;
	});

	[Fact]
	public Task HeldKey_ActsOnce() => OnTable((window, _, model, _) =>
	{
		Headless.Press(window, Key.Right);
		Headless.Press(window, Key.Right);

		Assert.Equal(1, model.PileCount);
		return Task.CompletedTask;
	});

	[Fact]
	public Task Delete_AsksAndTheTableHearsNothingMeanwhile() => OnTable(async (window, _, model, dialogs) =>
	{
		var word = model.Current!.Id;
		Headless.Tap(window, Key.Delete);
		await Headless.SettleAsync();
		Headless.Tap(window, Key.Right);

		Assert.True(dialogs.Asking);
		Assert.Equal(word, model.Current!.Id);
		await Headless.SnapshotAsync(window, "table-delete");

		Headless.Tap(window, Key.Escape);
		Assert.False(dialogs.Asking);
		Assert.Equal(word, model.Current!.Id);
	});

	[Fact]
	public Task Drag_ToPile_RemembersTheCard() => OnTable((window, _, model, _) =>
	{
		Drag(window, new Point(1190, 420));

		Assert.Equal(1, model.PileCount);
		return Task.CompletedTask;
	});

	[Fact]
	public Task Drag_ToDeck_BringsThePreviousCardBack() => OnTable((window, table, model, _) =>
	{
		var first = model.Current!.Id;
		Headless.Tap(window, Key.Right);
		Dispatcher.UIThread.RunJobs();

		Drag(window, new Point(270, 425));

		Assert.Equal(first, model.Current!.Id);
		Assert.Equal(0, model.PileCount);
		Assert.False(table.PileVisible);
		return Task.CompletedTask;
	});

	[Fact]
	public Task Pile_GrowsWithEachCard() => OnTable(async (window, _, model, _) =>
	{
		for (var i = 0; i < 7; i++)
			Headless.Tap(window, Key.Right);

		Assert.Equal(7, model.PileCount);
		await Headless.SnapshotAsync(window, "table-pile");
	});

	[Fact]
	public Task FinishedDeck_SaysSo() => OnTable(async (window, table, model, _) =>
	{
		Assert.Equal("", table.CardText);
		Assert.True(model.Empty!.CanPracticeNow);
		await Headless.SnapshotAsync(window, "table-finished");
	}, deck: 3);

	[Theory]
	[InlineData(1200, 4)]
	[InlineData(740, 3)]
	public Task DeckPicker_FillsRows(int width, int columns) => Headless.Run(async () =>
	{
		var decks = Enumerable.Range(1, 5).Select(id => new DeckDto(id, $"Deck {id}", "en", "WeightBased")).ToArray();
		var picker = DeckPicker.Create(decks, null, _ => { }, () => { });
		var window = Headless.Show(new Modal(picker, 840, () => { }), width, 900);
		await Headless.SettleAsync();

		var grid = picker.GetVisualDescendants().OfType<WrapPanel>().Single();
		var tiles = grid.Children.ToArray();
		Assert.Equal(columns, tiles.Count(tile => Math.Abs(tile.Bounds.Y - tiles[0].Bounds.Y) < 10));
		Assert.True(grid.Bounds.Width - tiles[columns - 1].Bounds.Right < 8);
		window.Close();
	});
	[Fact]
	public Task DeckPickerAndHelp_Open() => OnTable(async (window, table, _, _) =>
	{
		table.ShowDeckPicker();
		await Headless.SnapshotAsync(window, "table-deck-picker");
		Headless.Tap(window, Key.Escape);
		table.ShowHelp();
		await Headless.SnapshotAsync(window, "table-help");
	});

	[Fact]
	public Task Recycle_WithMotion_RunsToTheEnd() => Headless.Run(async () =>
	{
		var services = Headless.Services().CreateScope().ServiceProvider;
		var model = services.GetRequiredService<TrainingViewModel>();
		var animator = new Animator { Instant = true };
		var table = new CasinoTable(model, animator);
		var window = Headless.Show(table);
		await model.EnterAsync();
		table.FocusTable();
		for (var i = 0; i < 8; i++)
			Headless.Tap(window, Key.Right);

		// Frames are fed by hand: the headless window does not tick while nothing changes.
		var pending = new List<Action<TimeSpan>>();
		animator.FrameSource = pending.Add;
		animator.Instant = false;
		var refresh = model.RefreshAsync();
		for (var frame = 0; !refresh.IsCompleted && frame < 900; frame++)
		{
			var due = pending.ToList();
			pending.Clear();
			due.ForEach(step => step(TimeSpan.FromMilliseconds(frame * 16)));
			Dispatcher.UIThread.RunJobs();
			await Task.Yield();
		}

		Assert.True(refresh.IsCompletedSuccessfully);
		Assert.Equal(0, model.PileCount);
		window.Close();
	});

	// Poses met only mid-movement: the pictures show whether perspective and shadow hold up.
	[Fact]
	public Task TurningCard_ShowsFaceUntilItsEdge() => Headless.Run(async () =>
	{
		var word = new WordDto { Value = "serendipity", Translations = [new("счастливая случайность")] };
		var card = new CardControl { Pose = new Pose(1000, 620, 8, 0.8, Spin: 52, TiltX: 12, Lift: 70) };
		card.Show(word, false);
		var turned = new CardControl { Pose = new Pose(420, 620, -10, 0.7, Spin: 130, Lift: 50) };
		var diagonal = new CardControl { Pose = new Pose(720, 260, 0, 0.8, Lift: 110) };
		diagonal.Pose = diagonal.Pose with { Diagonal = CardControl.EdgeAngle(diagonal.Pose) - 25 };
		diagonal.Show(word, true);
		var canvas = new Canvas { Width = 1440, Height = 900 };
		canvas.Children.AddRange([card, turned, diagonal]);
		for (var i = 0; i < 18; i++)
		{
			var bent = new BentCard("card-back");
			bent.Arch(720, 800, 4 + i * 2, 0.62, i < 6 ? i * 16 : 105);
			canvas.Children.Add(bent);
		}

		var window = Headless.Show(canvas);
		Assert.Equal("serendipity", card.ShownText);
		await Headless.SnapshotAsync(window, "cards");
		window.Close();
	});

	[Fact]
	public Task ClickOnTheDeck_OpensTheChoiceOfDecks() => OnTable((window, table, _, _) =>
	{
		window.MouseDown(new Point(270, 425), MouseButton.Left);
		window.MouseUp(new Point(270, 425), MouseButton.Left);
		Dispatcher.UIThread.RunJobs();

		Assert.Contains(table.GetVisualDescendants().OfType<TextBlock>(), text => text.Text == Strings.ChooseDeck && text.IsEffectivelyVisible);
		return Task.CompletedTask;
	});

	// While the thrown card flies the buttons must lie still.
	[Fact]
	public Task Buttons_StayPutWhileTheCardFlies() => Headless.Run(async () =>
	{
		var services = Headless.Services().CreateScope().ServiceProvider;
		var model = services.GetRequiredService<TrainingViewModel>();
		var animator = new Animator { Instant = true };
		var table = new CasinoTable(model, animator);
		var window = Headless.Show(table);
		await model.EnterAsync();
		await Headless.SettleAsync();
		List<(double, double, bool)> Buttons() => [.. table.GetVisualDescendants().OfType<ChipButton>()
			.Where(button => button.Tag is TextBlock)
			.Select(button => (Canvas.GetLeft(button), Canvas.GetTop(button), button.IsVisible))];
		var before = Buttons();

		// Frames that never come keep the card in the air.
		animator.FrameSource = _ => { };
		animator.Instant = false;
		var answer = model.RememberAsync();
		Dispatcher.UIThread.RunJobs();

		Assert.False(answer.IsCompleted);
		Assert.Equal(before, Buttons());
		window.Close();
	});

	// The heading of a side stays clear of the writing below it, however long that is.
	[Fact]
	public Task ALongAnswer_StaysBelowTheHeading() => Headless.Run(async () =>
	{
		var explanation = string.Join(' ', Enumerable.Repeat("a very long explanation of the word", 14));
		var card = new CardControl { Pose = new Pose(300, 220, 0, 1) };
		var window = Headless.Show(new Canvas { Children = { card } }, 600, 440);
		card.Show(new WordDto
		{
			Value = "narrow lake",
			Translations = [new("узкое озеро", TranslationKind.Translation), new(explanation, TranslationKind.Explanation)],
		}, true);
		await Headless.SettleAsync();

		var heading = card.GetVisualDescendants().OfType<TextBlock>().First(text => text.Text == Strings.Translation.ToUpper(CultureInfo.CurrentCulture));
		var answer = card.GetVisualDescendants().OfType<ScrollViewer>().Single();
		Assert.True(answer.TranslatePoint(default, card)!.Value.Y >= heading.TranslatePoint(new Point(0, heading.Bounds.Height), card)!.Value.Y);
		await Headless.SnapshotAsync(window, "card-long-answer");
		window.Close();
	});

	// Picks the card up by its middle and lets go at the point.
	private static void Drag(Window window, Point to)
	{
		window.MouseDown(new Point(720, 430), MouseButton.Left);
		window.MouseMove(new Point(720, 450));
		window.MouseMove(to);
		window.MouseUp(to, MouseButton.Left);
		Dispatcher.UIThread.RunJobs();
	}
}
