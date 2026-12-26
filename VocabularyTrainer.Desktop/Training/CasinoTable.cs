using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace VocabularyTrainer.Desktop.Training;

/// <summary>The casino table: deck, card, discard pile, scissors and chips on a 1440×900 surface scaled to the window.</summary>
public sealed class CasinoTable : UserControl
{
	private const double DeckScale = 0.46;
	private const double PileScale = 0.42;
	private const double TapDistance = 8;
	private const int ShuffleCards = 18;
	private const double ShuffleScale = 0.62;

	private static readonly Pose Centre = new(720, 430, -1.2, 1, TiltX: CardControl.ReadingTilt, Lift: 58);
	private static readonly Pose DeckPose = new(270, 420, -6, DeckScale, Spin: 180, Lift: 30);
	// The shuffle happens in the middle of the cloth, where it can be seen.
	private static readonly Pose ShuffleSpot = new(720, 450, 0, ShuffleScale, Spin: 180, Lift: 4);
	private static readonly Point PileCentre = new(1170, 420);
	private static readonly Point ScissorsCentre = new(720, 12);

	private readonly TrainingSession _session;
	private readonly Animator _animator;
	private readonly Canvas _table = new() { Width = 1440, Height = 900, ClipToBounds = true };
	private readonly Image _deck = Art.Picture("deck-full", 340, 260);
	private readonly Canvas _pile = new();
	private readonly CardControl _card = new();
	// Cards in the air or cut apart live here, above the table and below the dialog.
	private readonly Canvas _flying = new();
	private readonly ScissorsControl _scissors = new();
	private readonly TextBlock _deckCount = Art.Text("", 17, Art.Sage);
	private readonly TextBlock _pileCount = Art.Text("", 17, Art.Sage);
	private readonly TextBlock _left = Art.Text("", 30, Art.Ivory, Art.Serif);
	private readonly TextBlock _done = Art.Text("", 30, Art.Ivory, Art.Serif);
	private readonly Control _pileZone;
	private readonly Control _deckZone;
	private readonly Ellipse _scissorsZone = new() { Fill = Brush.Parse("#59ff5a4a"), IsVisible = false, IsHitTestVisible = false };
	private readonly ChipButton _back;
	private readonly ChipButton _flip;
	private readonly ChipButton _remember;
	private readonly Control _finished;
	private readonly TextBlock _finishedTitle = Art.Text(Strings.DeckFinished, 32, Art.Ivory, Art.Serif);
	private Control _restart = null!;
	private readonly Control _confirmation;
	private readonly TextBlock _question = Art.Text("", 22, Art.Ivory, Art.Serif);

	// One throw per card in the pile, so Back and redraws keep the others where they fell.
	private readonly List<Pose> _throws = [];
	private readonly Random _random = new(11);

	private Point? _pressed;
	private Point _grip;
	private bool _dragging;
	private bool _busy;

	// The card under the pointer chases this pose like a weight on a spring.
	private Pose _target = Centre;
	private Vector _velocity;
	private bool _following;

	public CasinoTable(TrainingSession session, Animator animator)
	{
		Art.Preload();
		_session = session;
		_animator = animator;
		Focusable = true;

		_back = ChipButton.Create("chip-back", Strings.Back, "←", () => _ = BackAsync());
		_flip = ChipButton.Create("chip-flip", Strings.Flip, "↑", () => _ = FlipAsync());
		_remember = ChipButton.Create("chip-good", Strings.Remembered, "→", () => _ = RememberAsync());
		_pileZone = BuildZone(Strings.ToPile, PileCentre);
		_deckZone = BuildZone(Strings.ToDeck, new Point(DeckPose.X, DeckPose.Y + 10), 260, captionBelow: true);
		_finished = BuildFinished();
		_confirmation = BuildConfirmation();
		Build();

		_card.Cursor = new Cursor(StandardCursorType.Hand);
		_card.PointerPressed += OnCardPressed;
		_card.PointerMoved += OnCardMoved;
		_card.PointerReleased += OnCardReleased;
		_card.PointerExited += (_, _) => { if (_pressed is null && !_busy) Follow(Centre); };
		_card.PointerCaptureLost += (_, _) => _ = ReturnDraggedCardAsync();

		ShowState();
		RenderOptions.SetBitmapInterpolationMode(_table, BitmapInterpolationMode.MediumQuality);
		Content = new Viewbox { Child = _table };
	}

	public string FrameReport => _animator.Report();
	public bool AskingToDelete => _confirmation.IsVisible;
	public bool PileVisible => _pile.Children.Count > 0;
	public string CardText => _card.ShownText;

	public Task FlipAsync() => RunAsync(async () =>
	{
		if (_session.Current is null)
			return;

		var origin = _card.Pose;
		var turned = false;
		_session.Flip();
		await _animator.RunAsync(580, t =>
		{
			var eased = Animator.EaseInOut(t);
			var arc = Math.Sin(Math.PI * eased);
			var pose = Pose.Between(origin, Centre, eased);
			pose = pose with
			{
				Lift = pose.Lift + 110 * arc,
				Scale = pose.Scale + 0.06 * arc,
			};

			// The words change while the card stands edge-on to the viewer.
			var angle = eased * 180;
			if (!turned && angle >= CardControl.EdgeAngle(pose))
			{
				turned = true;
				_card.Show(_session.Current!, _session.Revealed);
			}

			// Half a turn apart, the two sides lie in the same plane.
			_card.Pose = pose with
			{
				Diagonal = turned
					? angle - 180
					: angle,
			};
		});
	});

	public Task RememberAsync() => RunAsync(async () =>
	{
		var origin = _card.Pose;
		var word = _session.Current;
		var revealed = _session.Revealed;
		if (!_session.Remember())
			return;

		var target = NextThrow();
		var thrown = new CardControl { IsHitTestVisible = false, Pose = origin };
		thrown.Show(word!, revealed);
		_flying.Children.Add(thrown);
		_card.IsVisible = false;

		// The next card is dealt while the thrown one is still in the air.
		var landing = FlyAsync(thrown, origin, target, 520, 80, Animator.EaseOut);
		await _animator.RunAsync(150, _ => { });
		var dealing = DealAsync();
		await landing;
		_flying.Children.Remove(thrown);
		_throws.Add(target);
		ShowPile();
		await dealing;
	});

	public Task BackAsync() => RunAsync(async () =>
	{
		var current = _session.Current;
		var origin = _card.Pose;
		var revealed = _session.Revealed;
		if (!_session.Back())
			return;

		var start = _throws[^1];
		_throws.RemoveAt(_throws.Count - 1);
		ShowPile();
		ShowCounts();

		CardControl? leaving = null;
		if (current is not null)
		{
			leaving = new CardControl { IsHitTestVisible = false, Pose = origin };
			leaving.Show(current, revealed);
			_flying.Children.Add(leaving);
		}

		_card.Show(_session.Current!, false);
		_card.IsVisible = true;
		_card.Pose = start;
		var withdrawn = Task.CompletedTask;
		if (leaving is not null)
		{
			withdrawn = FlyAsync(leaving, origin, DeckPose, 440, 30, Animator.EaseInOut);
			await _animator.RunAsync(170, _ => { });
		}

		await FlyAsync(_card, start, Centre, 560, 110, Animator.Settle);
		await withdrawn;
		if (leaving is not null)
			_flying.Children.Remove(leaving);
	});

	/// <summary>The pile is swept back into the deck, shuffled and dealt again.</summary>
	public Task RestartAsync() => RunAsync(async () =>
	{
		if (_session.PileCount == 0)
			return;

		if (_session.Current is not null)
			return;

		_finished.IsVisible = false;
		await GatherAsync();
		await ShuffleAsync();
		await PutDeckBackAsync();
		_session.Restart();
		await DealAsync();
	});

	// The pile leaves top card first, each a moment after the one before, and stacks up in the middle.
	private async Task GatherAsync()
	{
		var flights = new List<Task>();
		while (_pile.Children.Count > 0)
		{
			var card = (CardControl)_pile.Children[^1];
			_pile.Children.RemoveAt(_pile.Children.Count - 1);
			var place = ShuffleSpot with { Lift = 4 + flights.Count * 2 };
			card.CastsShadow = flights.Count == 0;
			_flying.Children.Add(card);
			flights.Add(FlyAsync(card, card.Pose, place, 440, 110, Animator.EaseInOut));
			await _animator.RunAsync(75, _ => { });
		}

		await Task.WhenAll(flights);
		_throws.Clear();
	}

	// A riffle shuffle: cut, lift the inner edges, let the halves interleave, then bridge them into one stack.
	private async Task ShuffleAsync()
	{
		_flying.Children.Clear();
		// Cards are added in their final order, so the drawing order is right once they interleave.
		var cards = Enumerable.Range(0, ShuffleCards)
			// Only the lowest card of each half casts a shadow.
			.Select(i => new CardControl { IsHitTestVisible = false, CastsShadow = i < 2, Pose = ShuffleSpot with { Lift = 4 + i * 2 } })
			.ToList();
		_flying.Children.AddRange(cards);

		static int Side(int i) => i % 2 == 0 ? -1 : 1;

		// Cut into two halves and raise the edges that face each other.
		var cut = cards.Select((_, i) => ShuffleSpot with { X = ShuffleSpot.X + Side(i) * 185, Lift = 6 + i / 2 * 4 }).ToList();
		await MoveAllAsync(cards, cut, 320);
		var raised = cut.Select((pose, i) => pose with
		{
			X = ShuffleSpot.X + Side(i) * 158,
			TiltY = -Side(i) * 27,
			Lift = pose.Lift + 62,
		}).ToList();
		await MoveAllAsync(cards, raised, 240);

		// The lowest card of either half falls first, alternately.
		var woven = cards.Select((_, i) => ShuffleSpot with { X = ShuffleSpot.X + Side(i) * 62, Lift = 4 + i * 2 }).ToList();
		await _animator.RunAsync(900, t =>
		{
			for (var i = 0; i < cards.Count; i++)
			{
				var own = Math.Clamp((t * 900 - i * 38) / 200, 0, 1);
				cards[i].Pose = Pose.Between(raised[i], woven[i], own * own);
			}
		});

		var squared = cards.Select((_, i) => ShuffleSpot with { Lift = 4 + i * 2 }).ToList();
		await MoveAllAsync(cards, squared, 200);
		await BridgeAsync(cards);
	}

	private async Task BridgeAsync(List<CardControl> cards)
	{
		const double Bend = 105;
		var arches = cards.Select(_ => new BentCard { IsHitTestVisible = false }).ToList();

		void Place(int i, double bend) => arches[i].Arch(ShuffleSpot.X, ShuffleSpot.Y, 4 + i * 2, ShuffleScale, bend);

		for (var i = 0; i < arches.Count; i++)
			Place(i, 0);

		var shadow = Art.At(Art.Picture("shadow", 640, 470), 0, 0, 640, 470);
		shadow.RenderTransform = new MatrixTransform(Projection.Flat(ShuffleSpot.X + 10, ShuffleSpot.Y + 14, 0, 0, ShuffleScale * 1.05));
		shadow.Opacity = 0.7;

		_flying.Children.Clear();
		_flying.Children.Add(shadow);
		_flying.Children.AddRange(arches);
		await _animator.RunAsync(340, t =>
		{
			for (var i = 0; i < arches.Count; i++)
				Place(i, Bend * Animator.EaseInOut(t));
		});
		await _animator.RunAsync(160, _ => { });

		// The cascade: the bottom card springs flat first and the rest follow it down.
		await _animator.RunAsync(760, t =>
		{
			for (var i = 0; i < arches.Count; i++)
			{
				var own = Math.Clamp((t * 760 - i * 32) / 180, 0, 1);
				Place(i, Bend * (1 - own * own));
			}
		});

		_flying.Children.Clear();
		_flying.Children.AddRange(cards);
	}

	private Task MoveAllAsync(List<CardControl> cards, List<Pose> targets, int milliseconds)
	{
		var start = cards.Select(card => card.Pose).ToList();
		return _animator.RunAsync(milliseconds, t =>
		{
			for (var i = 0; i < cards.Count; i++)
				cards[i].Pose = Pose.Between(start[i], targets[i], Animator.EaseInOut(t));
		});
	}

	// The squared deck goes back to its place and the next card is dealt from it.
	private async Task PutDeckBackAsync()
	{
		var cards = _flying.Children.OfType<CardControl>().ToList();
		await MoveAllAsync(cards, cards.Select((_, i) => DeckPose with { Lift = 4 + i * 1.5 }).ToList(), 380);
		_flying.Children.Clear();
	}

	/// <summary>Asks first, as the WinForms client does.</summary>
	public void AskDelete()
	{
		if (_busy || _session.Current is null)
			return;

		_question.Text = string.Format(Strings.DeleteQuestion, _session.Current.Value);
		_confirmation.IsVisible = true;
	}

	public Task ConfirmDeleteAsync(bool delete)
	{
		if (!_confirmation.IsVisible)
			return Task.CompletedTask;

		_confirmation.IsVisible = false;
		return RunAsync(async () =>
		{
			if (delete)
				await CutAsync();
			else
				await ReturnAsync();
		});
	}

	// The scissors come to the card, snip it and go back; the halves fall apart.
	private async Task CutAsync()
	{
		var origin = _card.Pose;
		var word = _session.Current!;
		var held = new Pose(720, 400, 0, 0.82, TiltX: CardControl.ReadingTilt, Lift: 80);
		await FlyAsync(_card, origin, held, 320, 20, Animator.EaseInOut);

		var below = new Point(720, 660);
		// Picked up, so above everything until they are back.
		_scissors.ZIndex = 1;
		await _animator.RunAsync(380, t => PlaceScissors(Animator.EaseInOut(t), below, -90, 1.25, 26));
		await _animator.RunAsync(240, t =>
		{
			var eased = t * t;
			_scissors.Open = 26 - 25 * eased;
			_scissors.Place(below.X, below.Y - 190 * eased, 70, -90, 1.25);
		});

		var halves = new[] { true, false }.Select(left =>
		{
			var half = new CardControl { IsHitTestVisible = false, Pose = held };
			half.Show(word, _session.Revealed);
			half.Cut(left);
			_flying.Children.Add(half);
			return (Card: half, Side: left ? -1 : 1);
		}).ToList();
		_card.IsVisible = false;

		await _animator.RunAsync(520, t =>
		{
			var fall = t * t;
			foreach (var (card, side) in halves)
			{
				card.Pose = held with
				{
					X = held.X + side * (30 * t + 90 * fall),
					Y = held.Y + 420 * fall,
					Angle = side * 34 * t,
					TiltY = side * 25 * t,
					Lift = 40 + 30 * t,
				};
				card.Opacity = 1 - fall;
			}

			// Back to their place while the halves are still falling.
			var home = Animator.EaseInOut(t);
			_scissors.Open = 1 + (ScissorsControl.Resting - 1) * home;
			PlaceScissors(1 - home, new Point(below.X, below.Y - 190), -90, 1.25, _scissors.Open);
		});

		_scissors.ZIndex = 0;
		_flying.Children.Clear();
		_session.Delete();
		await DealAsync();
	}

	// Part of the way from where the scissors lie to the cutting position.
	private void PlaceScissors(double t, Point to, double angle, double scale, double open)
	{
		_scissors.Open = ScissorsControl.Resting + (open - ScissorsControl.Resting) * t;
		_scissors.Place(
			ScissorsCentre.X + (to.X - ScissorsCentre.X) * t,
			ScissorsCentre.Y + (to.Y - ScissorsCentre.Y) * t,
			64 * t,
			-8 + (angle + 8) * t,
			0.82 + (scale - 0.82) * t);
	}

	public async Task PlayDemoAsync()
	{
		await Task.Delay(900);
		await FlipAsync();
		await FlipAsync();
		for (var i = 0; i < 4; i++)
			await RememberAsync();
		await BackAsync();
		AskDelete();
		await ConfirmDeleteAsync(true);
		while (_session.Current is not null)
			await RememberAsync();
		await RestartAsync();
	}

	protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
	{
		base.OnAttachedToVisualTree(e);
		_animator.Surface = TopLevel.GetTopLevel(this);
		Focus();
	}

	protected override void OnKeyDown(KeyEventArgs e)
	{
		base.OnKeyDown(e);
		e.Handled = true;
		if (AskingToDelete)
		{
			if (e.Key is Key.Enter or Key.Escape)
				_ = ConfirmDeleteAsync(e.Key == Key.Enter);
			return;
		}

		switch (e.Key)
		{
			case Key.Up or Key.Space:
				_ = FlipAsync();
				break;
			case Key.Right:
				_ = RememberAsync();
				break;
			case Key.Left:
				_ = BackAsync();
				break;
			case Key.Delete or Key.Back:
				AskDelete();
				break;
			default:
				e.Handled = false;
				break;
		}
	}

	private async Task RunAsync(Func<Task> movement)
	{
		// Input during a movement is ignored, so a card is never thrown twice.
		if (_busy || _confirmation.IsVisible)
			return;

		_busy = true;
		Settled();
		try
		{
			await movement();
		}
		finally
		{
			_busy = false;
			ShowState();
		}
	}

	// An arc above the table: the card rises, turns over on the way and lands.
	private Task FlyAsync(CardControl card, Pose start, Pose end, int milliseconds, double height, Func<double, double> ease) =>
		_animator.RunAsync(milliseconds, t =>
		{
			var travel = ease(t);
			var turn = Animator.EaseInOut(t);
			var arc = Math.Sin(Math.PI * Math.Min(1, t * 1.05));
			var pose = Pose.Between(start, end, travel);
			card.Pose = pose with
			{
				Y = pose.Y - height * arc,
				Spin = start.Spin + (end.Spin - start.Spin) * turn,
				Lift = start.Lift + (end.Lift - start.Lift) * turn + height * arc * 0.6,
				TiltX = pose.TiltX + 14 * arc * (height / 110),
			};
		});

	private Task ReturnAsync() => FlyAsync(_card, _card.Pose, Centre, 420, 30, Animator.Settle);

	private async Task DealAsync()
	{
		ShowCounts();
		if (_session.Current is null)
		{
			_card.IsVisible = false;
			return;
		}

		_card.Show(_session.Current, false);
		_card.Pose = DeckPose;
		_card.IsVisible = true;
		await FlyAsync(_card, DeckPose, Centre, 620, 100, Animator.Settle);
	}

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
		if (_busy || _confirmation.IsVisible || !e.GetCurrentPoint(_table).Properties.IsLeftButtonPressed)
			return;

		_pressed = e.GetPosition(_table);
		var held = Projection.Table(_pressed.Value, _card.Pose.Lift);
		_grip = new Point(held.X - _card.Pose.X, held.Y - _card.Pose.Y);
		e.Pointer.Capture(_card);
	}

	private void OnCardMoved(object? sender, PointerEventArgs e)
	{
		if (_busy || _confirmation.IsVisible)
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
		var returning = _session.PileCount > 0 && OverDeck(now);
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
		_deckZone.IsVisible = _session.PileCount > 0;
		_deckZone.Opacity = returning ? 1 : 0.55;
		_scissorsZone.IsVisible = true;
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

		if (!dragged)
			_ = FlipAsync();
		else if (OverPile(point))
			_ = RememberAsync();
		else if (OverScissors(point))
			AskDelete();
		else if (OverDeck(point) && _session.PileCount > 0)
			_ = BackAsync();
		else
			_ = RunAsync(ReturnAsync);
	}

	// A lost capture (another window, a system gesture) must not leave the card hanging.
	private Task ReturnDraggedCardAsync()
	{
		if (_pressed is null)
			return Task.CompletedTask;

		EndDrag();
		return RunAsync(ReturnAsync);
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

	private static bool OverPile(Point point) => Projection.Table(point) is { X: > 1000, Y: > 200 and < 660 };

	private static bool OverDeck(Point point) => Projection.Table(point) is { X: < 460, Y: > 290 and < 620 };

	private static bool OverScissors(Point point) => Point.Distance(Projection.Table(point), ScissorsCentre) < 150;

	// ---- State ---------------------------------------------------------------

	private Pose NextThrow() => new(
		PileCentre.X + (_random.NextDouble() - 0.5) * 80,
		PileCentre.Y + (_random.NextDouble() - 0.5) * 56,
		(_random.NextDouble() - 0.5) * 70,
		PileScale,
		Spin: 180,
		Lift: 3);

	// An empty pile draws nothing at all.
	private void ShowPile()
	{
		while (_pile.Children.Count > _throws.Count)
			_pile.Children.RemoveAt(_pile.Children.Count - 1);

		while (_pile.Children.Count < _throws.Count)
			_pile.Children.Add(Resting(_throws[_pile.Children.Count]));
	}

	private void ShowCounts()
	{
		_deckCount.Text = string.Format(Strings.InDeck, _session.DeckCount);
		_deckCount.IsVisible = _session.DeckCount > 0;
		_pileCount.Text = string.Format(Strings.InPile, _session.PileCount);
		_pileCount.IsVisible = _session.PileCount > 0;
		_left.Text = (_session.DeckCount + (_session.Current is null ? 0 : 1)).ToString();
		_done.Text = _session.PileCount.ToString();

		ShowDeck(_session.DeckCount);
	}

	// The stack gets visibly thinner as it is dealt.
	private void ShowDeck(int count)
	{
		_deck.IsVisible = count > 0;
		_deck.Source = Art.Load(count > 6
			? "deck-full"
			: count > 1 ? "deck-half" : "deck-last");
	}

	private static CardControl Resting(Pose pose) => new() { IsHitTestVisible = false, Pose = pose };

	private void ShowState()
	{
		ShowCounts();
		var word = _session.Current;
		_card.IsVisible = word is not null;
		if (word is not null && !_dragging && !_confirmation.IsVisible)
		{
			_card.Show(word, _session.Revealed);
			_card.Pose = Centre;
		}

		_finished.IsVisible = word is null;
		// With every word deleted there is nothing to shuffle.
		_restart.IsVisible = _session.PileCount > 0;
		_finishedTitle.Text = _session.PileCount > 0
			? Strings.DeckFinished
			: Strings.NoWordsLeft;
		_back.IsEnabled = _session.PileCount > 0;
		_flip.IsEnabled = word is not null;
		_remember.IsEnabled = word is not null;
	}

	// ---- Layout --------------------------------------------------------------

	private void Build()
	{
		var title = new StackPanel();
		var name = Art.Text(Strings.DeckName, 28, Art.Ivory, Art.Serif);
		var mode = Art.Text(Strings.Mode, 15, Art.Sage);
		name.HorizontalAlignment = mode.HorizontalAlignment = HorizontalAlignment.Left;
		title.Children.AddRange([name, mode]);
		Canvas.SetLeft(title, 48);
		Canvas.SetTop(title, 30);

		_scissors.Place(ScissorsCentre.X, ScissorsCentre.Y, 0, -8, 0.82);
		// The button is the area under the scissors; they themselves move about.
		var scissors = new ChipButton { Content = new Border { Background = Brushes.Transparent } };
		scissors.PointerEntered += (_, _) => _scissors.Open = 24;
		scissors.PointerExited += (_, _) => _scissors.Open = ScissorsControl.Resting;
		scissors.Click += (_, _) => AskDelete();

				_table.Children.AddRange(
		[
			Art.Picture("table", 1440, 900),
			OnScreen(_deck, DeckPose.X, DeckPose.Y, 340, 260),
			title,
			Counter(_left, Strings.Left, 1270),
			Counter(_done, Strings.Done, 1370),
			OnTable(_scissorsZone, ScissorsCentre, 320, 160),
			OnScreen(scissors, ScissorsCentre.X, ScissorsCentre.Y, 270, 130),
			OnScreen(Art.Text(Strings.DeleteWord, 15, Art.Ivory), ScissorsCentre.X, ScissorsCentre.Y + 100, 260, 22),
			// Below the cards in the drawing order: the scissors lie on the cloth and cards pass over them.
			_scissors,
			OnScreen(_deckCount, DeckPose.X, DeckPose.Y + 135, 220, 26),
			OnScreen(_pileCount, PileCentre.X, PileCentre.Y + 150, 220, 26),
			_pileZone,
			_deckZone,
			_pile,
			Art.At(_finished, Centre.X, Centre.Y, 420, 130),
			ChipShadow("chip-back", 560),
			ChipShadow("chip-flip", 720),
			ChipShadow("chip-good", 880),
			Chip(_back, 560),
			Chip(_flip, 720),
			Chip(_remember, 880),
			_card,
			_flying,
			_confirmation,
		]);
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

	private static Image ChipShadow(string name, double x)
	{
		var seen = Projection.Screen(x, 780);
		var shadow = ChipButton.Shadow(name);
		return Art.At(shadow, seen.X, seen.Y, shadow.Width, shadow.Height);
	}

	// The chip pictures are rendered in place, so their centres must land exactly there.
	private static ChipButton Chip(ChipButton chip, double x)
	{
		var seen = Projection.Screen(x, 780);
		Canvas.SetLeft(chip, seen.X - 75);
		Canvas.SetTop(chip, seen.Y - 70);
		return chip;
	}

	private static Control Counter(TextBlock number, string label, double x)
	{
		var panel = new StackPanel();
		panel.Children.AddRange([number, Art.Text(label, 13, Art.Sage)]);
		return Art.At(panel, x, 64, 90, 60);
	}

	private static Control BuildZone(string caption, Point place, double height = 320, bool captionBelow = false)
	{
		var zone = new Panel { IsVisible = false, IsHitTestVisible = false };
		var label = Art.Text(caption, 18, Brush.Parse("#ffe29a"));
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
				Fill = Brush.Parse("#20ffe29a"),
				Stroke = Brush.Parse("#ffe29a"),
				StrokeThickness = 3,
				StrokeDashArray = [4, 3],
				RadiusX = 26,
				RadiusY = 26,
			},
			label,
		]);
		return OnTable(zone, place, 310, height);
	}

	private Control BuildFinished()
	{
		var restart = new ChipButton
		{
			Content = new Border
			{
				BorderBrush = Art.Gold,
				BorderThickness = new Thickness(2),
				CornerRadius = new CornerRadius(14),
				Padding = new Thickness(36, 16),
				Child = Art.Text(Strings.Restart, 20, Art.Ivory, Art.Serif),
			},
			HorizontalAlignment = HorizontalAlignment.Center,
		};
		restart.Click += (_, _) => _ = RestartAsync();

		var panel = new StackPanel { Spacing = 20, IsVisible = false };
		_restart = restart;
		panel.Children.AddRange([_finishedTitle, restart]);
		return panel;
	}

	private Control BuildConfirmation()
	{
		Button Answer(string text, bool delete)
		{
			var button = new Button { Content = text, MinWidth = 150, MinHeight = 52, FontSize = 17, Focusable = false, HorizontalContentAlignment = HorizontalAlignment.Center };
			button.Click += (_, _) => _ = ConfirmDeleteAsync(delete);
			return button;
		}

		var answers = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 20, HorizontalAlignment = HorizontalAlignment.Center };
		answers.Children.AddRange([Answer(Strings.Delete, true), Answer(Strings.Cancel, false)]);
		var body = new StackPanel { Spacing = 28 };
		body.Children.AddRange([_question, answers]);

		return new Border
		{
			IsVisible = false,
			Width = 1440,
			Height = 900,
			Background = Brush.Parse("#90000000"),
			Child = new Border
			{
				Width = 520,
				Padding = new Thickness(30),
				CornerRadius = new CornerRadius(18),
				Background = Brush.Parse("#3c0c15"),
				BorderBrush = Art.Gold,
				BorderThickness = new Thickness(2),
				HorizontalAlignment = HorizontalAlignment.Center,
				VerticalAlignment = VerticalAlignment.Center,
				Child = body,
			},
		};
	}
}
