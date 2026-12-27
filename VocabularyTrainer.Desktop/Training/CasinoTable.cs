using System.ComponentModel;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Media.Transformation;
using Avalonia.Threading;
using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.Desktop.Presentation;
using VocabularyTrainer.Desktop.Resources;
using VocabularyTrainer.Desktop.Settings;
using VocabularyTrainer.Desktop.Styling;
using VocabularyTrainer.Desktop.Views;

namespace VocabularyTrainer.Desktop.Training;

/// <summary>
/// The table: deck, card, discard pile, scissors and buttons on a 1440×900 surface scaled to the window.
/// It draws the <see cref="TrainingViewModel"/> and performs the movements the model asks for.
/// </summary>
public sealed partial class CasinoTable : UserControl, ITrainingStage
{
	private const double DeckScale = 0.46;
	private const double PileScale = 0.42;
	private const double TapDistance = 8;
	private const double ChipRow = 780;

	// The table picture is wider than the surface, so that a window of another shape shows cloth, not bars.
	private const double ClothWidth = 1760;
	private const double ClothHeight = 1120;

	// Where the card is read: in the middle of the table, or above the platen of the typewriter.
	private readonly Pose Centre = Art.Typewriter
		? new(720, 192, -0.4, 0.86, TiltX: CardControl.ReadingTilt, Lift: 46)
		: new(720, 430, -1.2, 1, TiltX: CardControl.ReadingTilt, Lift: 58);
	// Where the basket stands (casino.py renders its picture about this point) and where its middle is seen.
	private static readonly Point BinStand = new(1185, 195);
	private static readonly Point BinCentre = Projection.Table(new Point(1172, 222));
	// Level with the pile across the table.
	private static Pose DeckPose => new(270, PileCentre.Y, -6, DeckScale, Spin: 180, Lift: 30);
	// The typewriter's tray lies lower (casino.py), clear of the basket above it.
	private static Point PileCentre => new(1170, Art.Typewriter ? 490 : 420);
	private static readonly Point ScissorsCentre = new(720, 12);

	private readonly TrainingViewModel _model;
	private readonly Animator _animator;
	private readonly Look _look = Look.Current;
	private readonly Canvas _table = new() { Width = 1440, Height = 900 };
	private readonly Image _deck;
	private readonly Canvas _pile = new();
	private readonly CardControl _card = new() { IsVisible = false };
	// Cards in the air or cut apart live here, above the table.
	private readonly Canvas _flying = new();
	private readonly ScissorsControl _scissors = new();
	private readonly Image _bin = new() { IsHitTestVisible = false };
	private bool _rocking;
	private readonly TextBlock _deckCount;
	private readonly TextBlock _pileCount;
	private readonly StackPanel _counters = new() { Orientation = Orientation.Horizontal, Spacing = 34 };
	private readonly TextBlock _deckName;
	private readonly TextBlock _algorithm;
	private readonly Control _pileZone;
	private readonly Control _deckZone;
	private readonly Ellipse _scissorsZone = new() { Fill = Brush.Parse("#59ff5a4a"), IsVisible = false, IsHitTestVisible = false };
	private readonly Canvas _chips = new() { Width = 1440, Height = 900 };
	private readonly Dictionary<string, (ChipButton Button, Image Shadow)> _chipSet = [];
	private readonly Border _empty = new() { Width = 620, IsVisible = false };
	private readonly Panel _overlay = new();
	private readonly ChipButton _deckPile = new() { Content = new Border { Background = Brushes.Transparent } };
	private readonly Panel _deckCountPlate;
	private readonly Panel _pileCountPlate;

	// One throw per card in the pile, so Back and redraws keep the others where they fell.
	private readonly List<(Pose Pose, string Back, int Piece)> _throws = [];
	private readonly Random _random = new(11);
	private readonly HashSet<Key> _held = [];
	private readonly DispatcherTimer _clock = new() { Interval = TimeSpan.FromSeconds(20) };

	private Point? _pressed;
	private Point _grip;
	private bool _dragging;

	// The card under the pointer chases this pose like a weight on a spring.
	private Pose _target;
	private Vector _velocity;
	private bool _following;

	public CasinoTable(TrainingViewModel model, Animator animator)
	{
		_model = model;
		_animator = animator;
		Focusable = true;
		ClipToBounds = true;
		_target = Centre;

		var ink = Look.Brush(_look.TableInk);
		var muted = Look.Brush(_look.TableMuted);
		_deck = Art.Picture(DeckPicture("full", Art.BackPicture(CardBack.Classic)), 340, 260);
		_deckCount = Art.Text("", 17, muted);
		_pileCount = Art.Text("", 17, muted);
		_deckName = Art.Text("", 28, ink, Art.Serif);
		_algorithm = Art.Text("", 15, muted);
		_deckCountPlate = Plated(_deckCount);
		_pileCountPlate = Plated(_pileCount);
		_pileZone = BuildZone(Strings.ToPile, PileCentre);
		_deckZone = BuildZone(Strings.ToDeck, new Point(DeckPose.X, DeckPose.Y + 10), 260, captionBelow: true);
		_clock.Tick += (_, _) => _model.Tick();
		Art.CardFace = Art.FaceOnTable(model.CardFace);
		Art.BackOfDeck = deck => Art.BackPicture(model.BackOfDeck(deck));
		// Only the backs in use: all ten would cost tens of megabytes.
		foreach (var back in model.Decks.Select(deck => Art.BackOfDeck(deck.Id)).Prepend(Art.BackOfDeck(0)).Distinct())
			Art.Preload(back, DeckPicture("full", back), DeckPicture("half", back), DeckPicture("last", back));
		// A picture decoded in the middle of a movement would be a visible stall.
		Art.Preload(Art.Toned("paper-sheet"));
		Art.Preload(Art.CardFace, $"{Art.CardFace}-reverse", "shadow", "scissors-lower", "scissors-lower-shadow", "scissors-upper", "scissors-upper-shadow");
		if (Art.Typewriter)
		{
			Art.Preload("paper-ball");
			_bin.Source = Art.Picture("wastebasket", 260, 260).Source;
		}
		Build();

		_card.Cursor = new Cursor(StandardCursorType.Hand);
		_card.PointerPressed += OnCardPressed;
		_card.PointerMoved += OnCardMoved;
		_card.PointerReleased += OnCardReleased;
		_card.PointerExited += (_, _) => { if (_pressed is null && !Busy) Follow(Centre); };
		_card.PointerCaptureLost += (_, _) => _ = ReturnDraggedCardAsync();
		_card.PointerWheelChanged += (_, e) => _card.Scroll(-e.Delta.Y * 48);

		RenderOptions.SetBitmapInterpolationMode(_table, BitmapInterpolationMode.MediumQuality);
		// The cloth is larger than the surface and shows beyond it, so nothing on the way may clip.
		Content = new Panel { Children = { new Viewbox { Child = _table, ClipToBounds = false, Margin = new Thickness(0, ShellView.BarSpace, 0, 0) }, _overlay } };

		// A rebuilt table shows what the last one held.
		_model.Stage = this;
		if (_model.Current is { } current)
		{
			_card.Show(current, _model.AnswerSide);
			_card.Pose = Centre;
			_card.IsVisible = true;
		}

		while (_throws.Count < _model.PileCount)
		{
			var (deck, word) = _model.PileCards[_throws.Count];
			_throws.Add((NextThrow(), Art.BackOfDeck(deck), word));
		}
		ShowPile();
		Render(null);
	}

	public string FrameReport => _animator.Report();
	public bool PileVisible => _pile.Children.Count > 0;
	public string CardBackShown => _card.Back;
	public Size CardPiece => _card.Proportions;
	public IReadOnlyList<string> PileBacks => [.. _pile.Children.Cast<CardControl>().Select(card => card.Back)];
	public string CardText => _card.IsVisible ? _card.ShownText : "";

	/// <summary>What a screen reader is told: the word, the answer or why there is no card.</summary>
	public string Spoken => _spoken.Text ?? "";

	// Unseen; a screen reader reads it out when it changes.
	private readonly TextBlock _spoken = new() { Width = 1, Height = 1, Opacity = 0, IsHitTestVisible = false };

	private void Announce()
	{
		var text = _model.Current is { } word
			? _model.AnswerSide
				? string.Format(Strings.AnswerAccessibleName, word.PrimaryTranslation)
				: string.Format(Strings.WordAccessibleName, word.Value)
			: _model.Empty is { } empty ? $"{empty.Title}. {empty.Message}" : null;
		// Between two cards there is nothing to say.
		if (text is not null && text != _spoken.Text)
			_spoken.Text = text;
	}

	private bool Busy => _model.Runner.IsBusy;

	/// <summary>Takes the keyboard back, as after a dialog.</summary>
	public void FocusTable() => Focus();

	protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
	{
		base.OnAttachedToVisualTree(e);
		_animator.Surface = TopLevel.GetTopLevel(this);
		_model.PropertyChanged += OnModelChanged;
		_clock.Start();
		Render(null);
		Focus();
	}

	protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
	{
		_model.PropertyChanged -= OnModelChanged;
		_clock.Stop();
		base.OnDetachedFromVisualTree(e);
	}

	private void OnModelChanged(object? sender, PropertyChangedEventArgs e) => Render(e.PropertyName);

	protected override void OnKeyDown(KeyEventArgs e)
	{
		base.OnKeyDown(e);
		if (e.Handled || _overlay.Children.Count > 0)
			return;

		Func<Task>? action = e.Key switch
		{
			Key.Up or Key.Space => _model.FlipAsync,
			Key.Right => RememberAsync,
			Key.D3 or Key.NumPad3 => () => _model.GradeAsync(ReviewGrade.Good),
			Key.Down or Key.D1 or Key.NumPad1 => () => _model.GradeAsync(ReviewGrade.Again),
			Key.D2 or Key.NumPad2 => () => _model.GradeAsync(ReviewGrade.Hard),
			Key.D4 or Key.NumPad4 => () => _model.GradeAsync(ReviewGrade.Easy),
			Key.Left => _model.UndoAsync,
			Key.Z when e.KeyModifiers.HasFlag(KeyModifiers.Control) => _model.UndoAsync,
			Key.Delete or Key.Back => DeleteAsync,
			_ => null,
		};
		if (action is null)
			return;

		e.Handled = true;
		// A key held down acts once, or one press would answer a whole stack.
		if (_held.Add(e.Key))
			_ = action();
	}

	protected override void OnKeyUp(KeyEventArgs e)
	{
		base.OnKeyUp(e);
		_held.Remove(e.Key);
	}

	protected override void OnLostFocus(Avalonia.Input.FocusChangedEventArgs e)
	{
		base.OnLostFocus(e);
		_held.Clear();
	}

	private async Task RememberAsync()
	{
		Settled();
		await _model.RememberAsync();
	}

	private async Task DeleteAsync()
	{
		Settled();
		await _model.DeleteAsync();
		await SettleAsync();
	}

	// After a refusal or a cancelled question the card may be anywhere: it comes back to the middle.
	private async Task SettleAsync()
	{
		if (_card.IsVisible && _model.Current is not null && !Busy && Distance(_card.Pose, Centre) > 1)
			await ReturnAsync();
	}

	private static double Distance(Pose a, Pose b) => Math.Abs(a.X - b.X) + Math.Abs(a.Y - b.Y) + Math.Abs(a.Scale - b.Scale) * 100;

	// ---- Following the pointer -------------------------------------------------

	private void Follow(Pose target)
	{
		_target = target;
		if (_following)
			return;

		_following = true;
		_animator.Loop(seconds =>
		{
			if (!_following)
				return false;

			var pose = _card.Pose;
			var offset = new Vector(_target.X - pose.X, _target.Y - pose.Y);
			_velocity += (offset * 420 - _velocity * 32) * seconds;
			var next = Pose.Between(pose, _target, 1 - Math.Exp(-14 * seconds)) with
			{
				X = pose.X + _velocity.X * seconds,
				Y = pose.Y + _velocity.Y * seconds,
			};
			// A dragged card swings and leans with its speed.
			if (_dragging)
				next = next with
				{
					Angle = Math.Clamp(_velocity.X / 130, -13, 13),
					TiltY = Math.Clamp(_velocity.X / 80, -20, 20),
					TiltX = CardControl.ReadingTilt + Math.Clamp(-_velocity.Y / 80, -16, 16),
				};
			_card.Pose = next;

			_following = _dragging || offset.Length > 0.4 || _velocity.Length > 4
				|| Math.Abs(next.TiltX - _target.TiltX) > 0.2 || Math.Abs(next.TiltY - _target.TiltY) > 0.2 || Math.Abs(next.Lift - _target.Lift) > 0.3;
			return _following;
		});
	}

	private void Settled()
	{
		_following = false;
		_velocity = default;
	}

	// ---- Dragging ------------------------------------------------------------

	private void OnCardPressed(object? sender, PointerPressedEventArgs e)
	{
		Focus();
		if (Busy || !e.GetCurrentPoint(_table).Properties.IsLeftButtonPressed)
			return;

		_pressed = e.GetPosition(_table);
		var held = Projection.Table(_pressed.Value, _card.Pose.Lift);
		_grip = new Point(held.X - _card.Pose.X, held.Y - _card.Pose.Y);
		e.Pointer.Capture(_card);
	}

	private void OnCardMoved(object? sender, PointerEventArgs e)
	{
		if (Busy || _overlay.Children.Count > 0)
			return;

		var now = e.GetPosition(_table);
		if (_pressed is not { } start)
		{
			// The card leans towards a hovering mouse.
			var over = Projection.Table(now, Centre.Lift);
			var x = Math.Clamp((over.X - Centre.X) / 250, -1, 1);
			var y = Math.Clamp((over.Y - Centre.Y) / 165, -1, 1);
			Follow(Centre with { TiltY = x * 9, TiltX = Centre.TiltX - y * 8, Lift = Centre.Lift + 14, Scale = 1.02 });
			return;
		}

		var shift = now - start;
		if (!_dragging && Math.Abs(shift.X) + Math.Abs(shift.Y) < TapDistance)
			return;

		_dragging = true;
		var point = Projection.Table(now, 80);
		var returning = _model.CanUndo && OverDeck(now);
		var target = returning
			? new Pose(point.X, point.Y, DeckPose.Angle, 0.55, Spin: 180, Lift: 70)
			: OverScissors(now)
				? new Pose(point.X, point.Y + 40, 0, 0.45, TiltX: CardControl.ReadingTilt, Lift: 60)
				: new Pose(point.X - _grip.X * 0.8, point.Y - _grip.Y * 0.8, 0, 0.8, TiltX: CardControl.ReadingTilt, Lift: 80);
		if (_animator.Instant)
			_card.Pose = target;
		else
			Follow(target);
		_pileZone.IsVisible = true;
		_pileZone.Opacity = OverPile(now) ? 1 : 0.55;
		_deckZone.IsVisible = _model.CanUndo;
		_deckZone.Opacity = returning ? 1 : 0.55;
		_scissorsZone.IsVisible = true;
		if (OverScissors(now) && _scissorsZone.Opacity < 1)
			_ = RockAsync();
		_scissorsZone.Opacity = OverScissors(now) ? 1 : 0.4;
		_scissors.Open = OverScissors(now) ? 26 : ScissorsControl.Resting;
	}

	private void OnCardReleased(object? sender, PointerReleasedEventArgs e)
	{
		if (_pressed is null)
			return;

		var point = e.GetPosition(_table);
		var dragged = _dragging;
		EndDrag();
		e.Pointer.Capture(null);
		_ = DropAsync(point, dragged);
	}

	// A tap on the left half turns the card, on the right half says "I remember"; a drag goes where it was let go.
	private async Task DropAsync(Point point, bool dragged)
	{
		if (!dragged)
		{
			if (Projection.Table(point, Centre.Lift).X < Centre.X)
				await _model.FlipAsync();
			else
				await _model.RememberAsync();
			return;
		}

		if (OverPile(point))
			await _model.DiscardAsync();
		else if (OverScissors(point))
			await _model.DeleteAsync();
		else if (OverDeck(point) && _model.CanUndo)
			await _model.UndoAsync();

		await SettleAsync();
	}

	// A lost capture (another window, a system gesture) must not leave the card hanging.
	private Task ReturnDraggedCardAsync()
	{
		if (_pressed is null)
			return Task.CompletedTask;

		EndDrag();
		return ReturnAsync();
	}

	private void EndDrag()
	{
		_pressed = null;
		_dragging = false;
		_pileZone.IsVisible = false;
		_deckZone.IsVisible = false;
		_scissorsZone.IsVisible = false;
		_scissors.Open = ScissorsControl.Resting;
		Settled();
	}

	// A small shake that dies down, about the foot of the basket.
	private async Task RockAsync()
	{
		if (!Art.Typewriter || _rocking)
			return;

		_rocking = true;
		await _animator.RunAsync(650, t => _bin.RenderTransform = new RotateTransform(5 * Math.Sin(t * 6 * Math.PI) * (1 - t)));
		_rocking = false;
	}

	private static bool OverPile(Point point) => Projection.Table(point) is { X: > 1000 } at && at.Y > PileCentre.Y - 220 && at.Y < PileCentre.Y + 240 && !(Art.Typewriter && OverScissors(point));

	private static bool OverDeck(Point point) => Projection.Table(point) is { X: < 460 } at && at.Y > DeckPose.Y - 130 && at.Y < DeckPose.Y + 200;

	// Or over the basket, which takes their place beside the typewriter.
	private static bool OverScissors(Point point) => Art.Typewriter
		? Point.Distance(Projection.Table(point), BinCentre) < 130
		: Point.Distance(Projection.Table(point), ScissorsCentre) < 150;

	// ---- State ---------------------------------------------------------------

	private void Render(string? property)
	{
		_deckName.Text = $"{_model.DeckName}  ▾";
		_algorithm.Text = string.Format(Strings.TrainingAlgorithmLabel, _model.AlgorithmName);

		_deckCount.Text = string.Format(Strings.InDeck, _model.DeckCount);
		_deckCountPlate.IsVisible = _model.DeckCount > 0;
		_pileCount.Text = string.Format(Strings.InPile, _model.PileCount);
		_pileCountPlate.IsVisible = _model.PileCount > 0;
		// The stack gets visibly thinner as it is dealt.
		_deck.IsVisible = _deckPile.IsVisible = _model.DeckCount > 0;
		_deck.Source = Art.Load(DeckPicture(_model.DeckCount > 6 ? "full" : _model.DeckCount > 1 ? "half" : "last", StackBack));

		if (property is null or nameof(TrainingViewModel.Status) or nameof(TrainingViewModel.HasSchedule))
			ShowCounters();
		if (property is null or nameof(TrainingViewModel.Current) or nameof(TrainingViewModel.Revealed) or nameof(TrainingViewModel.AnswerSide)
			or nameof(TrainingViewModel.CanUndo) or nameof(TrainingViewModel.Empty))
			ShowChips();
		if (property is null or nameof(TrainingViewModel.Empty))
			ShowEmpty();
		if (property is null or nameof(TrainingViewModel.Current) or nameof(TrainingViewModel.AnswerSide) or nameof(TrainingViewModel.Empty))
			Announce();
	}

	/// <summary>The back of the card lying on top of the stack.</summary>
	public string StackBack => Art.BackOfDeck(_model.TopDeckId ?? 0);

	private static string DeckPicture(string size, string back) => $"deck-{size}{back["card-back".Length..]}";

	private void ShowCounters()
	{
		var status = _model.Status;
		List<(int Number, string Label)> counters = [];
		if (_model.HasSchedule)
		{
			counters.Add((status.DueCount, Strings.DueCounter));
			counters.Add((status.NewCount, Strings.NewCounter));
		}

		counters.Add((status.ReviewedToday, Strings.TodayCounter));
		_counters.Children.Clear();
		foreach (var (number, label) in counters)
		{
			var panel = new StackPanel { MinWidth = 70 };
			panel.Children.AddRange([
				Art.Text(number.ToString(), 30, Look.Brush(_look.TableInk), Art.Serif),
				Art.Text(label, 13, Look.Brush(_look.TableMuted)),
			]);
			_counters.Children.Add(panel);
		}
	}

	// Which buttons lie on the table depends on whether the answer was seen.
	private void ShowChips()
	{
		// While a card is in the air there is no current one: the row stays as it lies, or it would jump twice.
		if (_model.Current is null && _model.Empty is null)
			return;

		var code = _model.Current?.AlgorithmCode;
		List<string> wanted = [];
		// "Back" keeps its place while a card is shown, so that the others do not shift when it becomes possible.
		if (_model.Current is not null || _model.CanUndo)
			wanted.Add("back");
		_chipSet["back"].Button.IsEnabled = _model.CanUndo;
		if (_model.Current is not null)
		{
			wanted.Add("flip");
			if (_model.Revealed)
				wanted.AddRange(_model.Grades.Select(grade => grade.ToString().ToLowerInvariant()));
			else
				wanted.Add("remember");
		}

		for (var i = 0; i < wanted.Count; i++)
			PlaceChip(_chipSet[wanted[i]], 720 + (i - (wanted.Count - 1) / 2.0) * 160);

		foreach (var (key, chip) in _chipSet)
			chip.Button.IsVisible = chip.Shadow.IsVisible = wanted.Contains(key);

		Relabel("flip", _model.AnswerSide ? Strings.ShowFlashcardWord : Strings.ShowFlashcardTranslation);
		Relabel("good", AlgorithmPresentation.GradeName(ReviewGrade.Good, code));
		Relabel("again", AlgorithmPresentation.GradeName(ReviewGrade.Again, code));
	}

	private void Relabel(string key, string label)
	{
		var button = _chipSet[key].Button;
		((TextBlock)button.Tag!).Text = label;
		Avalonia.Automation.AutomationProperties.SetName(button, label);
	}

	private static void PlaceChip((ChipButton Button, Image Shadow) chip, double x)
	{
		var seen = Projection.Screen(x, ChipRow);
		Move(chip.Button, seen.X - 75, seen.Y - 70);
		Move(chip.Shadow, seen.X - chip.Shadow.Width / 2, seen.Y - chip.Shadow.Height / 2);
	}

	// A chip that was not on the table appears in its place; only one already there slides.
	private static void Move(Control control, double x, double y)
	{
		var transitions = control.Transitions;
		if (!control.IsVisible)
			control.Transitions = null;
		Canvas.SetLeft(control, x);
		Canvas.SetTop(control, y);
		control.Transitions = transitions;
	}

	// Writing on a plate that hugs it, inside a box that can be placed by its centre.
	private static Panel Plated(Control text) => new() { Children = { Art.Plate(text, new Thickness(14, 4)) } };

	private void ShowEmpty()
	{
		var empty = _model.Empty;
		_empty.IsVisible = empty is not null;
		if (empty is null)
			return;

		_card.IsVisible = false;
		var buttons = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Center, ItemSpacing = 10, LineSpacing = 10 };
		void Add(bool wanted, string text, Func<Task> action, ButtonKind kind = ButtonKind.Secondary, string? hint = null)
		{
			if (!wanted)
				return;

			var button = Ui.Button(text, () => _ = action(), kind);
			button.Focusable = false;
			if (hint is not null)
				ToolTip.SetTip(button, hint);
			buttons.Children.Add(button);
		}

		Add(empty.CanPracticeNow, Strings.PracticeNow, _model.PracticeNowAsync, ButtonKind.Primary, Strings.PracticeNowHint);
		Add(empty.CanRefresh, Strings.RefreshTraining, _model.RefreshAsync, empty.CanPracticeNow ? ButtonKind.Secondary : ButtonKind.Primary, Strings.RefreshHint);
		Add(empty.CanAddWord, Strings.AddWords, () => { _model.AddWord(); return Task.CompletedTask; }, ButtonKind.Primary);
		Add(true, Strings.ChooseDeck, () => { ShowDeckPicker(); return Task.CompletedTask; });

		var title = Ui.Heading(empty.Title, 28);
		title.HorizontalAlignment = HorizontalAlignment.Center;
		var message = Ui.Text(empty.Message, 16, wrap: true);
		message.TextAlignment = TextAlignment.Center;
		_empty.Child = Ui.Panel(Ui.Column(18, title, new ScrollViewer { Content = message, MaxHeight = 220 }, buttons), 28);
	}

	// ---- Layout --------------------------------------------------------------

	private void Build()
	{
		var cloth = Art.At(Art.Picture(_look.Table, ClothWidth, ClothHeight), 720, 450, ClothWidth, ClothHeight);

		var deckButton = new ChipButton { Content = _deckName };
		_deckName.IsHitTestVisible = true;
		deckButton.Click += (_, _) => ShowDeckPicker();
		var help = new ChipButton { Content = _algorithm, HorizontalAlignment = HorizontalAlignment.Left };
		_algorithm.IsHitTestVisible = true;
		help.Click += (_, _) => ShowHelp();
		ToolTip.SetTip(help, Strings.AlgorithmHelpHint);
		deckButton.HorizontalAlignment = HorizontalAlignment.Left;
		var title = Art.Plate(new StackPanel { Spacing = 4, Children = { deckButton, help } }, new Thickness(18, 8, 18, 10));
		Canvas.SetLeft(title, 34);
		Canvas.SetTop(title, 22);
		var counters = Art.Plate(_counters, new Thickness(12, 6, 12, 8));
		Canvas.SetRight(counters, 34);
		Canvas.SetTop(counters, 22);

		// The stack itself is the way to another deck, as on the old table.
		var lift = new TransformOperationsTransition { Property = RenderTransformProperty, Duration = TimeSpan.FromMilliseconds(160) };
		_deck.Transitions = [lift];
		_deckPile.PointerEntered += (_, _) => _deck.RenderTransform = TransformOperations.Parse("translate(0px, -8px)");
		_deckPile.PointerExited += (_, _) => _deck.RenderTransform = TransformOperations.Parse("translate(0px, 0px)");
		_deckPile.Click += (_, _) => ShowDeckPicker();
		ToolTip.SetTip(_deckPile, Strings.ChooseDeck);
		Avalonia.Automation.AutomationProperties.SetName(_deckPile, Strings.ChooseDeck);

		var deletion = Art.Typewriter ? BinCentre : ScissorsCentre;
		_scissors.Place(ScissorsCentre.X, ScissorsCentre.Y, 0, -8, 0.82);
		_scissors.IsVisible = !Art.Typewriter;
		// The button is the area under the scissors; they themselves move about.
		var scissors = new ChipButton { Content = new Border { Background = Brushes.Transparent } };
		// The scissors open under the pointer; the basket is lit and rocks.
		scissors.PointerEntered += (_, _) =>
		{
			_scissors.Open = 24;
			_scissorsZone.Opacity = 1;
			_scissorsZone.IsVisible = Art.Typewriter;
			_ = RockAsync();
		};
		scissors.PointerExited += (_, _) =>
		{
			_scissors.Open = ScissorsControl.Resting;
			_scissorsZone.IsVisible = false;
		};
		scissors.Click += (_, _) => _ = DeleteAsync();
		ToolTip.SetTip(scissors, Strings.DeleteWordHint);
		Avalonia.Automation.AutomationProperties.SetName(scissors, Strings.DeleteWordButton);

		AddChip("back", Strings.UndoAnswer, "←", _model.UndoAsync);
		AddChip("flip", Strings.ShowFlashcardTranslation, "↑", _model.FlipAsync);
		AddChip("remember", Strings.IRemember, "→", RememberAsync, "good");
		AddChip("again", Strings.AgainGrade, "1 · ↓", () => _model.GradeAsync(ReviewGrade.Again));
		AddChip("hard", Strings.HardGrade, "2", () => _model.GradeAsync(ReviewGrade.Hard));
		AddChip("good", Strings.GoodGrade, "3 · →", () => _model.GradeAsync(ReviewGrade.Good));
		AddChip("easy", Strings.EasyGrade, "4", () => _model.GradeAsync(ReviewGrade.Easy));

		Avalonia.Automation.AutomationProperties.SetLiveSetting(_spoken, Avalonia.Automation.AutomationLiveSetting.Polite);

		_table.Children.AddRange(
		[
			cloth,
			_spoken,
			OnScreen(_deck, DeckPose.X, DeckPose.Y, 340, 260),
			OnScreen(_deckPile, DeckPose.X, DeckPose.Y, 260, 180),
			title,
			counters,
			OnTable(_scissorsZone, deletion, Art.Typewriter ? 220 : 320, 160),
			OnScreen(scissors, deletion.X, deletion.Y, Art.Typewriter ? 180 : 270, 150),
			OnScreen(Plated(Art.Text($"{Strings.DeleteWordButton} · {Strings.DeleteKey}", 15, Look.Brush(_look.TableInk))), deletion.X, deletion.Y + (Art.Typewriter ? 104 : 100), 320, 30),
			// Below the cards in the drawing order: the scissors lie on the cloth and cards pass over them.
			_scissors,
			.. Art.Typewriter ? [OnScreen(_bin, BinStand.X, BinStand.Y, 260, 260)] : Array.Empty<Control>(),
			OnScreen(_deckCountPlate, DeckPose.X, DeckPose.Y + (Art.Typewriter ? 150 : 135), 240, 32),
			OnScreen(_pileCountPlate, PileCentre.X, PileCentre.Y + 150, 240, 32),
			_pileZone,
			_deckZone,
			_pile,
			_chips,
			_card,
			_flying,
			_empty,
		]);
		Canvas.SetLeft(_empty, Centre.X - 310);
		Canvas.SetTop(_empty, 210);
	}

	private void AddChip(string key, string label, string shortcut, Func<Task> action, string? picture = null)
	{
		var image = $"{_look.Buttons}-{picture ?? key}";
		var button = ChipButton.Create(image, label, shortcut, () => { Focus(); _ = action(); });
		var shadow = ChipButton.Shadow(image);
		ToolTip.SetTip(button, key switch
		{
			"back" => Strings.UndoAnswerHint,
			"flip" => Strings.RevealHint,
			"remember" => Strings.RememberedHint,
			"again" => Strings.AgainHint,
			"hard" => Strings.HardHint,
			"easy" => Strings.EasyHint,
			_ => Strings.RecordGradeHint,
		});
		// Chips slide to their new places when the row changes.
		foreach (Control control in new Control[] { button, shadow })
		{
			Transitions transitions = [.. control.Transitions ?? [],
				new DoubleTransition { Property = Canvas.LeftProperty, Duration = TimeSpan.FromMilliseconds(260), Easing = new CubicEaseOut() }];
			if (!_animator.Instant)
				control.Transitions = transitions;
			control.IsVisible = false;
		}

		_chipSet[key] = (button, shadow);
		_chips.Children.Insert(0, shadow);
		_chips.Children.Add(button);
	}

	// A flat control keeps its upright shape, centred where the camera sees the table point.
	private static T OnScreen<T>(T control, double x, double y, double width, double height) where T : Control
	{
		var seen = Projection.Screen(x, y);
		return Art.At(control, seen.X, seen.Y, width, height);
	}

	// A control lying on the cloth.
	private static T OnTable<T>(T control, Point place, double width, double height) where T : Control
	{
		Art.At(control, 0, 0, width, height);
		control.RenderTransform = new MatrixTransform(Projection.Flat(place.X, place.Y, 1, 0, 1));
		return control;
	}

	private Control BuildZone(string caption, Point place, double height = 320, bool captionBelow = false)
	{
		var colour = _look.IsLight ? Color.Parse("#5a3c08") : Art.Night ? Color.Parse("#8a8a8a") : Color.Parse("#ffe29a");
		var zone = new Panel { IsVisible = false, IsHitTestVisible = false };
		var label = Art.Plate(Art.Text(caption, 18, Look.Brush(_look.TableInk)), new Thickness(12, 3));
		// Above the deck lie the scissors and their label, so that caption goes underneath.
		label.VerticalAlignment = captionBelow
			? VerticalAlignment.Bottom
			: VerticalAlignment.Top;
		label.Margin = captionBelow
			? new Thickness(0)
			: new Thickness(0, -30, 0, 0);
		// A negative margin stops at the height of the text, so the caption is moved past the deck counter instead.
		if (captionBelow)
			label.RenderTransform = new TranslateTransform(0, 58);
		zone.Children.AddRange(
		[
			new Rectangle
			{
				Fill = Look.Brush(Color.FromArgb(32, colour.R, colour.G, colour.B)),
				Stroke = Look.Brush(colour),
				StrokeThickness = 3,
				StrokeDashArray = [4, 3],
				RadiusX = 26,
				RadiusY = 26,
			},
			label,
		]);
		return OnTable(zone, place, 310, height);
	}

	// ---- Windows over the table ------------------------------------------------

	public void ShowDeckPicker() => Open(close => DeckPicker.Create(_model.Decks, _model.SelectedDeckId, id =>
	{
		close();
		_ = _model.SelectDeckAsync(id);
	}, close), 760);

	public void ShowHelp() => Open(close => TrainingHelp.Create(_model, close), 720);

	private void Open(Func<Action, Control> content, double width)
	{
		if (Busy || _overlay.Children.Count > 0)
			return;

		void Close()
		{
			_overlay.Children.Clear();
			Focus();
		}

		_overlay.Children.Add(new Modal(content(Close), width, Close));
	}
}
