using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using VocabularyTrainer.Client.Core.Models;

namespace VocabularyTrainer.Desktop.Training;

// The movements of the cards.
public sealed partial class CasinoTable
{
	private const int ShuffleCards = 18;
	private const double ShuffleScale = 0.62;

	// The shuffle happens in the middle of the cloth, where it can be seen.
	private static readonly Pose ShuffleSpot = new(720, 450, 0, ShuffleScale, Spin: 180, Lift: 4);

	// The thrown card is still in the air while the next one is dealt.
	private Task _landing = Task.CompletedTask;

	public async Task DealAsync(WordDto card)
	{
		Settled();
		_card.Show(card, false);
		_card.Pose = DeckPose;
		_card.IsVisible = true;
		var typing = Blank();
		await FlyAsync(_card, DeckPose, Centre, 620, 100, Animator.Settle);
		Type(typing);
	}

	public async Task FlipAsync()
	{
		Settled();
		var origin = _card.Pose;
		var turned = false;
		int? typing = null;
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
				_card.Show(_model.Current!, _model.AnswerSide);
				typing = Blank();
			}

			// Half a turn apart, the two sides lie in the same plane.
			_card.Pose = pose with
			{
				Diagonal = turned
					? angle - 180
					: angle,
			};
		});
		Type(typing);
	}

	public async Task DiscardAsync(WordDto card)
	{
		Settled();
		var origin = _card.Pose;
		var target = NextThrow();
		var thrown = new CardControl { IsHitTestVisible = false, Pose = origin };
		thrown.Show(card, _card.ShowsAnswer);
		_flying.Children.Add(thrown);
		_card.IsVisible = false;
		_throws.Add((target, thrown.Back, thrown.Piece));

		_landing = LandAsync(thrown, origin, target);
		await _animator.RunAsync(150, _ => { });
	}

	private async Task LandAsync(CardControl thrown, Pose origin, Pose target)
	{
		await FlyAsync(thrown, origin, target, 520, 80, Animator.EaseOut);
		// The table may have been cleared while the card was in the air.
		if (_flying.Children.Remove(thrown))
			ShowPile();
	}

	public async Task RecycleAsync()
	{
		await _landing;
		if (_pile.Children.Count == 0)
			return;

		await GatherAsync();
		await ShuffleAsync();
		await PutDeckBackAsync();
	}

	// Takes the letters off the sheet, to be typed once it lies still; null where nothing is typed.
	private int? Blank()
	{
		if (!Art.Typewriter || _animator.Instant)
			return null;

		_card.Type(0);
		return _card.Shown;
	}

	// Nothing waits for the typing: the next action may come at once.
	private void Type(int? sheet)
	{
		if (sheet is null)
			return;

		var letters = _card.Letters;
		var lasting = Math.Min(0.9, letters * 0.05);
		var elapsed = 0.0;
		_animator.Loop(seconds =>
		{
			if (_card.Shown != sheet)
				return false;

			elapsed += seconds;
			_card.Type(elapsed >= lasting ? letters : (int)(letters * elapsed / lasting));
			return elapsed < lasting;
		});
	}

	// The sheet is crumpled into a ball and thrown into the basket.
	private async Task CrumpleAsync()
	{
		var origin = _card.Pose;
		var small = origin with { Scale = 0.2, Angle = origin.Angle + 70, Lift = origin.Lift + 70 };
		await _animator.RunAsync(280, t =>
		{
			_card.Pose = Pose.Between(origin, small, t * t);
			_card.Opacity = 1 - t * t * t;
		});
		_card.IsVisible = false;
		_card.Opacity = 1;

		var ball = Art.Picture("paper-ball", 110, 110);
		ball.IsHitTestVisible = false;
		_flying.Children.Add(ball);
		var from = Projection.Screen(small.X, small.Y, small.Lift);
		var to = Projection.Screen(BinCentre.X, BinCentre.Y);
		await _animator.RunAsync(520, t =>
		{
			Canvas.SetLeft(ball, from.X + (to.X - from.X) * t - 55);
			Canvas.SetTop(ball, from.Y + (to.Y - from.Y) * t - 90 * Math.Sin(Math.PI * t) - 55);
			ball.RenderTransform = new RotateTransform(320 * t);
			ball.Opacity = t < 0.85 ? 1 : (1 - t) / 0.15;
		});
		_flying.Children.Remove(ball);
	}

	public async Task DestroyAsync(WordDto card)
	{
		Settled();
		if (Art.Typewriter)
		{
			await CrumpleAsync();
			return;
		}

		var origin = _card.Pose;
		var held = new Pose(720, 400, 0, 0.82, TiltX: CardControl.ReadingTilt, Lift: 80);
		var answer = _card.ShowsAnswer;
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
			half.Show(card, answer);
			half.Cut(left);
			_flying.Children.Add(half);
			return (Card: half, Side: left ? -1 : 1);
		}).ToList();
		_card.IsVisible = false;

		await _animator.RunAsync(520, t =>
		{
			var fall = t * t;
			foreach (var (half, side) in halves)
			{
				half.Pose = held with
				{
					X = held.X + side * (30 * t + 90 * fall),
					Y = held.Y + 420 * fall,
					Angle = side * 34 * t,
					TiltY = side * 25 * t,
					Lift = 40 + 30 * t,
				};
				half.Opacity = 1 - fall;
			}

			// Back to their place while the halves are still falling.
			var home = Animator.EaseInOut(t);
			_scissors.Open = 1 + (ScissorsControl.Resting - 1) * home;
			PlaceScissors(1 - home, new Point(below.X, below.Y - 190), -90, 1.25, _scissors.Open);
		});

		_scissors.ZIndex = 0;
		foreach (var (half, _) in halves)
			_flying.Children.Remove(half);
	}

	public async Task TakeBackAsync(WordDto? current, WordDto returning)
	{
		Settled();
		await _landing;
		var origin = _card.Pose;
		var thrown = _throws.Count > _model.PileCount;
		var start = thrown ? _throws[^1].Pose : DeckPose;
		if (thrown)
			_throws.RemoveAt(_throws.Count - 1);
		ShowPile();

		CardControl? leaving = null;
		if (current is not null)
		{
			leaving = new CardControl { IsHitTestVisible = false, Pose = origin };
			leaving.Show(current, _card.ShowsAnswer);
			_flying.Children.Add(leaving);
		}

		_card.Show(returning, false);
		_card.Pose = start;
		_card.IsVisible = true;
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
	}

	public void Clear()
	{
		Settled();
		_throws.Clear();
		_pile.Children.Clear();
		_flying.Children.Clear();
		_card.IsVisible = false;
	}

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
			await _animator.RunAsync(Math.Max(20, 420 / _throws.Count), _ => { });
		}

		await Task.WhenAll(flights);
	}

	// A riffle shuffle: cut, lift the inner edges, let the halves interleave, then bridge them into one stack.
	private async Task ShuffleAsync()
	{
		_flying.Children.Clear();
		// The shuffled stack shows the backs of the cards that were gathered.
		var backs = _throws.Select(thrown => (thrown.Back, thrown.Piece)).ToList();
		_throws.Clear();
		// Cards are added in their final order, so the drawing order is right once they interleave.
		var cards = Enumerable.Range(0, ShuffleCards)
			// Only the lowest card of each half casts a shadow.
			.Select(i => new CardControl { IsHitTestVisible = false, CastsShadow = i < 2, Pose = ShuffleSpot with { Lift = 4 + i * 2 } })
			.ToList();
		for (var i = 0; i < cards.Count; i++)
			cards[i].Wear(backs[i % backs.Count].Back, backs[i % backs.Count].Piece);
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
		var arches = cards.Select(card => new BentCard(card.Back) { IsHitTestVisible = false }).ToList();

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

	// The squared deck goes back to its place.
	private async Task PutDeckBackAsync()
	{
		var cards = _flying.Children.OfType<CardControl>().ToList();
		await MoveAllAsync(cards, cards.Select((_, i) => DeckPose with { Lift = 4 + i * 1.5 }).ToList(), 380);
		_flying.Children.Clear();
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

	// Sheets thrown into the wire tray lie nearly square to it.
	private Pose NextThrow() => new(
		PileCentre.X + (_random.NextDouble() - 0.5) * (Art.Typewriter ? 30 : 80),
		PileCentre.Y + (_random.NextDouble() - 0.5) * (Art.Typewriter ? 20 : 56),
		(_random.NextDouble() - 0.5) * (Art.Typewriter ? 14 : 70),
		PileScale,
		Spin: 180,
		Lift: 3);

	// An empty pile draws nothing at all. Only the top cards are drawn.
	private void ShowPile()
	{
		var shown = Math.Min(_throws.Count, 9);
		var first = _throws.Count - shown;
		var cards = _pile.Children.Cast<CardControl>().ToList();
		if (cards.Count == shown && cards.Select(card => (card.Pose, card.Back, card.Piece)).SequenceEqual(_throws.Skip(first)))
			return;

		_pile.Children.Clear();
		foreach (var (pose, back, piece) in _throws.Skip(first))
		{
			var card = new CardControl { IsHitTestVisible = false, Pose = pose };
			card.Wear(back, piece);
			_pile.Children.Add(card);
		}
	}
}
