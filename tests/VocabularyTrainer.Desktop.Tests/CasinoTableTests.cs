using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using VocabularyTrainer.Desktop.Training;

namespace VocabularyTrainer.Desktop.Tests;

public sealed class CasinoTableTests
{
	// Avalonia can be set up only once per process, so every test shares the session.
	private static readonly HeadlessUnitTestSession Headless = HeadlessUnitTestSession.StartNew(typeof(CasinoTableTests));

	public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>()
		.UseSkia()
		.UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });

	// Runs on the UI thread with motion off. Set VT_SNAPSHOTS to a folder to keep a picture of each scene.
	private Task OnTable(Action<Window, CasinoTable, TrainingSession> test, string? snapshot = null) => Headless.Dispatch(() =>
	{
		var session = new TrainingSession(DemoWords.Create());
		var table = new CasinoTable(session, new Animator { Instant = true });
		var window = new Window { Width = 1440, Height = 900, Content = table };
		window.Show();

		test(window, table, session);

		if (snapshot is not null && Environment.GetEnvironmentVariable("VT_SNAPSHOTS") is { Length: > 0 } folder)
		{
			Dispatcher.UIThread.RunJobs();
			window.CaptureRenderedFrame()!.Save(Path.Combine(folder, $"{snapshot}.png"));
		}

		window.Close();
	}, CancellationToken.None);

	private static void Press(Window window, Key key) => window.KeyPress(key, RawInputModifiers.None, PhysicalKey.None, null);

	[Fact]
	public Task Start_ShowsWordAndNoPile() => OnTable((_, table, _) =>
	{
		Assert.Equal("serendipity", table.CardText);
		Assert.False(table.PileVisible);
	}, "start");

	[Fact]
	public Task Up_ShowsTranslation() => OnTable((window, table, _) =>
	{
		Press(window, Key.Up);

		Assert.Equal("счастливая случайность", table.CardText);
	}, "translation");

	[Fact]
	public Task Right_ThenLeft_MovesCardToPileAndBack() => OnTable((window, table, session) =>
	{
		Press(window, Key.Right);
		Assert.True(table.PileVisible);

		Press(window, Key.Left);
		Assert.False(table.PileVisible);
		Assert.Equal("serendipity", session.Current!.Value);
	});

	[Fact]
	public Task Delete_AsksFirst() => OnTable((window, table, session) =>
	{
		Press(window, Key.Delete);
		Press(window, Key.Right);
		Assert.True(table.AskingToDelete);
		Assert.Equal("serendipity", session.Current!.Value);

		Press(window, Key.Escape);
		Assert.Equal("serendipity", session.Current!.Value);

		Press(window, Key.Delete);
		Press(window, Key.Enter);
		Assert.Equal("resilient", session.Current!.Value);
	});

	[Fact]
	public Task Drag_ToPile_RemembersTheCard() => OnTable((window, table, session) =>
	{
		Dispatcher.UIThread.RunJobs();
		window.MouseDown(new Point(720, 430), MouseButton.Left);
		window.MouseMove(new Point(900, 430));
		window.MouseMove(new Point(1190, 420));
		window.MouseUp(new Point(1190, 420), MouseButton.Left);

		Assert.Equal(1, session.PileCount);
	});

	[Fact]
	public Task Drag_ToDeck_BringsThePreviousCardBack() => OnTable((window, table, session) =>
	{
		Press(window, Key.Right);
		Dispatcher.UIThread.RunJobs();
		Drag(window, new Point(270, 425));

		Assert.Equal("serendipity", session.Current!.Value);
		Assert.Equal((7, 0), (session.DeckCount, session.PileCount));
		Assert.False(table.PileVisible);
	});

	[Fact]
	public Task Drag_ToDeck_WithEmptyPile_ReturnsTheCard() => OnTable((window, _, session) =>
	{
		Dispatcher.UIThread.RunJobs();
		Drag(window, new Point(270, 425));

		Assert.Equal("serendipity", session.Current!.Value);
		Assert.Equal((7, 0), (session.DeckCount, session.PileCount));
	});

	// Held over the deck, not yet let go: nothing has moved in the sitting.
	[Fact]
	public Task Drag_OverDeck_ChangesNothingUntilReleased() => OnTable((window, _, session) =>
	{
		Press(window, Key.Right);
		Dispatcher.UIThread.RunJobs();
		window.MouseDown(new Point(720, 430), MouseButton.Left);
		window.MouseMove(new Point(270, 425));

		Assert.Equal("resilient", session.Current!.Value);
	}, "to-deck");

	// Picks the card up by its middle and lets go at the point.
	private static void Drag(Window window, Point to)
	{
		window.MouseDown(new Point(720, 430), MouseButton.Left);
		window.MouseMove(new Point(560, 430));
		window.MouseMove(to);
		window.MouseUp(to, MouseButton.Left);
	}

	[Fact]
	public Task Pile_GrowsWithEachCard() => OnTable((window, table, session) =>
	{
		for (var i = 0; i < 5; i++)
			Press(window, Key.Right);

		Assert.Equal(5, session.PileCount);
	}, "pile");

	[Fact]
	public Task EmptyDeck_OffersRestart() => OnTable((window, _, session) =>
	{
		for (var i = 0; i < 8; i++)
			Press(window, Key.Right);

		Assert.Null(session.Current);
	}, "finished");

	[Fact]
	public Task Restart_SweepsThePileBackAndDeals() => OnTable((window, table, session) =>
	{
		for (var i = 0; i < 8; i++)
			Press(window, Key.Right);

		Assert.True(table.RestartAsync().IsCompletedSuccessfully);

		Assert.False(table.PileVisible);
		Assert.Equal("serendipity", session.Current!.Value);
		Assert.Equal((7, 0), (session.DeckCount, session.PileCount));
	}, "restarted");

	[Fact]
	public Task Bridge_ArchesTheCards() => OnTable((_, table, _) =>
	{
		var canvas = (Canvas)((Viewbox)table.Content!).Child!;
		for (var i = 0; i < 18; i++)
		{
			var card = new BentCard();
			card.Arch(720, 450, 4 + i * 2, 0.62, i < 6 ? i * 16 : 105);
			canvas.Children.Add(card);
		}
	}, "bridge");

	[Fact]
	public Task Restart_WithMotion_RunsToTheEnd() => Headless.Dispatch(() =>
	{
		var session = new TrainingSession(DemoWords.Create());
		var animator = new Animator { Instant = true };
		var table = new CasinoTable(session, animator);
		var window = new Window { Width = 1440, Height = 900, Content = table };
		window.Show();
		for (var i = 0; i < 8; i++)
			Press(window, Key.Right);

		// Frames are fed by hand: the headless window does not tick while nothing changes.
		var pending = new List<Action<TimeSpan>>();
		animator.FrameSource = pending.Add;
		animator.Instant = false;
		var restart = table.RestartAsync();
		for (var frame = 0; !restart.IsCompleted && frame < 900; frame++)
		{
			var due = pending.ToList();
			pending.Clear();
			due.ForEach(step => step(TimeSpan.FromMilliseconds(frame * 16)));
			Dispatcher.UIThread.RunJobs();
		}

		Assert.True(restart.IsCompletedSuccessfully);
		Assert.Equal((7, 0), (session.DeckCount, session.PileCount));
		window.Close();
	}, CancellationToken.None);

	[Fact]
	public Task AllWordsDeleted_OffersNoRestart() => OnTable((window, table, session) =>
	{
		while (session.Current is not null)
		{
			Press(window, Key.Delete);
			Press(window, Key.Enter);
		}

		Dispatcher.UIThread.RunJobs();
		var restart = table.RestartAsync();

		Assert.True(restart.IsCompletedSuccessfully);
		Assert.Null(session.Current);
		Assert.DoesNotContain(window.GetVisualDescendants().OfType<TextBlock>(), text => text.Text == "Начать заново" && text.IsEffectivelyVisible);
	}, "no-words");

	// Poses met only mid-movement: the pictures show whether perspective and shadow hold up.
	[Fact]
	public Task TurningCard_ShowsFaceUntilItsEdgeThenBack() => OnTable((window, table, _) =>
	{
		var card = new CardControl { Pose = new Pose(1000, 620, 8, 0.8, Spin: 52, TiltX: 12, Lift: 70) };
		card.Show(new("serendipity", ""), false);
		var turned = new CardControl { Pose = new Pose(420, 620, -10, 0.7, Spin: 130, Lift: 50) };
		var canvas = new Canvas();
		canvas.Children.AddRange([card, turned]);
		var diagonal = new CardControl { Pose = new Pose(720, 260, 0, 0.8, Lift: 110) };
		diagonal.Pose = diagonal.Pose with { Diagonal = CardControl.EdgeAngle(diagonal.Pose) - 25 };
		diagonal.Show(new("", "счастливая случайность"), true);
		canvas.Children.Add(diagonal);
		window.Content = new Panel { Width = 1440, Height = 900, Children = { canvas } };

		Assert.Equal("serendipity", card.ShownText);
	}, "turning");
}
