using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using VocabularyTrainer.Presentation.Settings;
using VocabularyTrainer.Ui.Training;

namespace VocabularyTrainer.Ui.Views;

/// <summary>
/// The saved card: a pen writes the word and its translation on it, it flies onto the deck and a blank
/// one comes up to take its place. A press anywhere skips to the end.
/// </summary>
internal sealed class CardFlight : Canvas
{
	private const int Milliseconds = 2200;
	private const double PenWidth = 34, PenHeight = 238;

	// Where the tip of the nib is in the picture of the pen.
	private const double Nib = 810.0 / 840;

	private readonly Rect _from;
	private readonly Rect _to;
	private readonly string _face;
	private readonly CardBack _back;
	private readonly Grid _card;
	private readonly Grid _fresh;
	private readonly Line _word;
	private readonly Line _translation;
	private readonly bool _hasTranslation;
	private readonly Image _pen = Art.Picture("pen", PenWidth, PenHeight);
	private readonly Action _landed;
	private readonly Action _done;
	private bool _hasLanded;
	private bool _finished;

	/// <param name="from">The editor's card and <paramref name="to"/> the deck it goes to, both on this surface.</param>
	public CardFlight(Rect from, Rect to, string word, string translation, string face, CardBack back, Action landed, Action done)
	{
		(_from, _to, _landed, _done) = (from, to, landed, done);
		_face = face;
		_back = back;
		_hasTranslation = !string.IsNullOrWhiteSpace(translation);
		Background = Brushes.Transparent;

		var (ink, second, _, _) = back switch
		{
			CardBack.Paper => Art.PaperWriting,
			CardBack.Sheets => Art.SheetWriting,
			_ => Art.WritingOf(face),
		};
		_word = new Line(word, 44, ink, from.Width - 90);
		_translation = new Line(translation, 30, second, from.Width - 90);
		var lines = new Canvas();
		Put(_word, (from.Width - _word.Full) / 2, from.Height * 0.36);
		Put(_translation, (from.Width - _translation.Full) / 2, from.Height * 0.36 + _word.LineHeight + 18);
		lines.Children.AddRange([_word, _translation]);

		_card = Blank(lines);
		_fresh = Blank(null);
		_fresh.IsVisible = false;

		_pen.RenderTransformOrigin = new RelativePoint(0.5, Nib, RelativeUnit.Relative);
		_pen.RenderTransform = new RotateTransform(35);
		_pen.Opacity = 0;
		Children.AddRange([_card, _fresh, _pen]);

		PointerPressed += (_, e) =>
		{
			e.Handled = true;
			Finish();
		};
	}

	public async Task RunAsync(Animator animator)
	{
		await animator.RunAsync(Milliseconds, Step);
		Finish();
	}

	public void Finish()
	{
		if (_finished)
			return;

		_finished = true;
		Land();
		_done();
	}

	private void Land()
	{
		if (_hasLanded)
			return;

		_hasLanded = true;
		_landed();
	}

	private Grid Blank(Control? writing)
	{
		var card = new Grid { Width = _from.Width, Height = _from.Height };
		if (_back == CardBack.Paper)
		{
			var scrap = new PaperScrap { Width = CardControl.CardWidth, Height = CardControl.CardHeight, Texture = "paper-sheet" };
			scrap.Cut(PaperScrap.Outline(1, mirrored: true));
			card.Children.Add(new Viewbox { Child = scrap, Stretch = Stretch.Fill });
		}
		else
		{
			card.Children.Add(new PaperCard { Face = _back == CardBack.Sheets ? "card-face-typewriter" : _face });
		}
		if (writing is not null)
			card.Children.Add(writing);
		Put(card, _from.X, _from.Y);
		return card;
	}

	private static void Put(Control control, double x, double y)
	{
		SetLeft(control, x);
		SetTop(control, y);
	}

	private void Step(double p)
	{
		if (_finished)
			return;

		var writing = Span(p, 0.08, 0.34);
		var translating = _hasTranslation ? Span(p, 0.38, 0.52) : 0;
		_word.Reveal(writing);
		_translation.Reveal(translating);
		MovePen(p, writing, translating);

		var flight = Animator.EaseInOut(Span(p, 0.6, 0.8));
		if (flight > 0)
		{
			var scale = 1 + (_to.Width * 0.62 / _from.Width - 1) * flight;
			var move = _to.Center - _from.Center;
			var arc = Math.Sin(flight * Math.PI) * _from.Height * 0.18;
			_card.RenderTransform = new TransformGroup
			{
				Children =
				[
					new ScaleTransform(scale, scale),
					new RotateTransform(-6 * flight),
					new TranslateTransform(move.X * flight, move.Y * flight - arc),
				],
			};
			_card.Opacity = 1 - Span(flight, 0.82, 1);
		}

		if (p >= 0.79)
			Land();

		var arrival = Span(p, 0.74, 1);
		if (arrival > 0)
		{
			_fresh.IsVisible = true;
			_fresh.RenderTransform = new TranslateTransform(0, (1 - Animator.Settle(arrival)) * (Bounds.Height - _from.Y));
		}
	}

	private void MovePen(double p, double writing, double translating)
	{
		var first = new Point(GetLeft(_word) + _from.X, GetTop(_word) + _from.Y + _word.LineHeight * 0.78);
		var second = new Point(GetLeft(_translation) + _from.X, GetTop(_translation) + _from.Y + _translation.LineHeight * 0.78);
		var tip = p < 0.34 || !_hasTranslation
			? first + new Vector(_word.Full * writing, 0)
			: Between(first + new Vector(_word.Full, 0), second, Animator.EaseInOut(Span(p, 0.34, 0.38)));
		if (_hasTranslation && p >= 0.38)
			tip = second + new Vector(_translation.Full * translating, 0);

		// The hand moves while it writes, comes down before and lifts off after.
		if (writing is > 0 and < 1 || translating is > 0 and < 1)
			tip += new Vector(0, Math.Sin(p * Milliseconds / 38) * 3.5);
		var liftStart = _hasTranslation ? 0.53 : 0.34;
		var liftEnd = _hasTranslation ? 0.6 : 0.41;
		var away = 1 - Animator.EaseOut(Span(p, 0, 0.08)) + Animator.EaseInOut(Span(p, liftStart, liftEnd));
		tip += new Vector(50 * away, -70 * away);

		_pen.Opacity = Math.Clamp(1 - away, 0, 1) * (Art.Night ? 0.6 : 1);
		Put(_pen, tip.X - PenWidth / 2, tip.Y - PenHeight * Nib);
	}

	private static Point Between(Point from, Point to, double t) => from + (to - from) * t;

	private static double Span(double p, double from, double to) => Math.Clamp((p - from) / (to - from), 0, 1);

	/// <summary>One line of handwriting that appears from left to right.</summary>
	private sealed class Line : Border
	{
		public Line(string value, double size, IBrush ink, double room)
		{
			var text = new TextBlock
			{
				Text = value,
				FontSize = size,
				Foreground = ink,
				FontFamily = new FontFamily("Segoe Print, Georgia"),
				TextTrimming = TextTrimming.CharacterEllipsis,
			};
			text.Measure(Size.Infinity);
			if (text.DesiredSize.Width > room)
			{
				text.FontSize = Math.Max(16, size * room / text.DesiredSize.Width);
				text.InvalidateMeasure();
				text.Measure(Size.Infinity);
			}

			Full = Math.Min(room, text.DesiredSize.Width);
			LineHeight = text.DesiredSize.Height;
			text.Width = Full;
			text.HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left;
			Child = new Canvas { Children = { text } };
			ClipToBounds = true;
			Height = LineHeight;
			Width = 0;
		}

		public double Full { get; }

		public double LineHeight { get; }

		public void Reveal(double share) => Width = Full * share;
	}
}
