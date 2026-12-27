using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using VocabularyTrainer.Client.Core.Models;

namespace VocabularyTrainer.Ui.Training;

/// <summary>The thing on the table that a card is deleted with.</summary>
public abstract class Eraser(Animator animator)
{
	protected Animator Animator { get; } = animator;

	/// <summary>The point of the table it takes cards at.</summary>
	public abstract Point Place { get; }

	/// <summary>The lit area shown while a card is dragged.</summary>
	public abstract Size Zone { get; }

	public abstract double ButtonWidth { get; }
	public abstract double LabelDrop { get; }

	/// <summary>Whether that area also lights up under a pointer that drags nothing.</summary>
	public virtual bool LightsUpOnHover => false;

	/// <summary>Whether it stands where the pile would otherwise take the card.</summary>
	public virtual bool CrowdsThePile => false;

	/// <summary>Decoded in advance, so that no movement stalls.</summary>
	public abstract IReadOnlyList<string> Pictures { get; }

	/// <summary>The control that stands on the table.</summary>
	public abstract Control Prop { get; }

	public abstract bool Takes(Point onTable);

	/// <summary>Shows that it is ready for a card.</summary>
	public virtual void Ready(bool ready) { }

	/// <summary>The same, more gently: only the pointer is over it.</summary>
	public virtual void Hover(bool over) => Ready(over);

	/// <summary>The pointer or a dragged card has just arrived.</summary>
	public virtual void Greet() { }

	/// <summary>Destroys the card, leaving it hidden.</summary>
	public abstract Task DestroyAsync(CardControl card, WordDto word, Canvas flying);
}

/// <summary>Scissors lying above the card: they cut it in two.</summary>
public sealed class ScissorsEraser : Eraser
{
	private const double Opened = 26;
	private static readonly Point Lying = new(720, 12);

	private readonly ScissorsControl _scissors = new();

	public ScissorsEraser(Animator animator) : base(animator) => _scissors.Place(Lying.X, Lying.Y, 0, -8, 0.82);

	public override Point Place => Lying;
	public override Size Zone => new(320, 160);
	public override double ButtonWidth => 270;
	public override double LabelDrop => 100;
	public override Control Prop => _scissors;

	public override IReadOnlyList<string> Pictures => [Art.Toned("scissors-lower"), "scissors-lower-shadow", Art.Toned("scissors-upper"), "scissors-upper-shadow"];

	public override bool Takes(Point onTable) => Point.Distance(onTable, Lying) < 150;

	public override void Ready(bool ready) => _scissors.Open = ready ? Opened : ScissorsControl.Resting;

	public override void Hover(bool over) => _scissors.Open = over ? 24 : ScissorsControl.Resting;

	public override async Task DestroyAsync(CardControl card, WordDto word, Canvas flying)
	{
		var origin = card.Pose;
		var held = new Pose(720, 400, 0, 0.82, TiltX: CardControl.ReadingTilt, Lift: 80);
		var answer = card.ShowsAnswer;
		await Animator.FlyAsync(card, origin, held, 320, 20, Animator.EaseInOut);

		var below = new Point(720, 660);
		// Picked up, so above everything until they are back.
		_scissors.ZIndex = 1;
		await Animator.RunAsync(380, t => MoveTo(Animator.EaseInOut(t), below, -90, 1.25, Opened));
		await Animator.RunAsync(240, t =>
		{
			var eased = t * t;
			_scissors.Open = Opened - (Opened - 1) * eased;
			_scissors.Place(below.X, below.Y - 190 * eased, 70, -90, 1.25);
		});

		var halves = new[] { true, false }.Select(left =>
		{
			var half = new CardControl { IsHitTestVisible = false, Pose = held };
			half.Show(word, answer);
			half.Cut(left);
			flying.Children.Add(half);
			return (Card: half, Side: left ? -1 : 1);
		}).ToList();
		card.IsVisible = false;

		await Animator.RunAsync(520, t =>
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
			MoveTo(1 - home, new Point(below.X, below.Y - 190), -90, 1.25, _scissors.Open);
		});

		_scissors.ZIndex = 0;
		foreach (var (half, _) in halves)
			flying.Children.Remove(half);
	}

	// Part of the way from where the scissors lie to the cutting position.
	private void MoveTo(double t, Point to, double angle, double scale, double open)
	{
		_scissors.Open = ScissorsControl.Resting + (open - ScissorsControl.Resting) * t;
		_scissors.Place(
			Lying.X + (to.X - Lying.X) * t,
			Lying.Y + (to.Y - Lying.Y) * t,
			64 * t,
			-8 + (angle + 8) * t,
			0.82 + (scale - 0.82) * t);
	}
}

/// <summary>A wastebasket beside the typewriter: the sheet is crumpled into a ball and thrown in.</summary>
public sealed class BasketEraser : Eraser
{
	// Where the basket stands (casino.py renders its picture about this point) and where its middle is seen.
	private static readonly Point Stand = new(1185, 195);
	private static readonly Point Middle = Projection.Table(new Point(1172, 222));

	private readonly Image _basket = new() { IsHitTestVisible = false };
	private bool _rocking;

	public BasketEraser(Animator animator) : base(animator)
	{
		_basket.Source = Art.Load("wastebasket");
		var seen = Projection.Screen(Stand.X, Stand.Y);
		Art.At(_basket, seen.X, seen.Y, 260, 260);
	}

	public override Point Place => Middle;
	public override Size Zone => new(220, 160);
	public override double ButtonWidth => 180;
	public override double LabelDrop => 104;
	public override bool LightsUpOnHover => true;
	public override bool CrowdsThePile => true;
	public override Control Prop => _basket;
	public override IReadOnlyList<string> Pictures => ["paper-ball", "wastebasket"];

	public override bool Takes(Point onTable) => Point.Distance(onTable, Middle) < 130;

	// A small shake that dies down, about the foot of the basket.
	public override async void Greet()
	{
		if (_rocking)
			return;

		_rocking = true;
		await Animator.RunAsync(650, t => _basket.RenderTransform = new RotateTransform(5 * Math.Sin(t * 6 * Math.PI) * (1 - t)));
		_rocking = false;
	}

	public override async Task DestroyAsync(CardControl card, WordDto word, Canvas flying)
	{
		var origin = card.Pose;
		var small = origin with { Scale = 0.2, Angle = origin.Angle + 70, Lift = origin.Lift + 70 };
		await Animator.RunAsync(280, t =>
		{
			card.Pose = Pose.Between(origin, small, t * t);
			card.Opacity = 1 - t * t * t;
		});
		card.IsVisible = false;
		card.Opacity = 1;

		var ball = Art.Picture("paper-ball", 110, 110);
		ball.IsHitTestVisible = false;
		flying.Children.Add(ball);
		var from = Projection.Screen(small.X, small.Y, small.Lift);
		var to = Projection.Screen(Middle.X, Middle.Y);
		await Animator.RunAsync(520, t =>
		{
			Canvas.SetLeft(ball, from.X + (to.X - from.X) * t - 55);
			Canvas.SetTop(ball, from.Y + (to.Y - from.Y) * t - 90 * Math.Sin(Math.PI * t) - 55);
			ball.RenderTransform = new RotateTransform(320 * t);
			ball.Opacity = t < 0.85 ? 1 : (1 - t) / 0.15;
		});
		flying.Children.Remove(ball);
	}
}
