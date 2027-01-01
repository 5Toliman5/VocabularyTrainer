using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace VocabularyTrainer.Ui.Training;

/// <summary>
/// A piece of office paper cut out with scissors. Its outline comes from the number of the word,
/// so no two cards are quite alike and each keeps its shape.
/// </summary>
internal sealed class PaperScrap : Control
{
	// The largest piece is as large as a printed card.
	private const double HalfWidth = 250;
	private const double HalfHeight = 165;

	private static readonly Point Middle = new(CardControl.CardWidth / 2, CardControl.CardHeight / 2);
	private static readonly IPen Edge = new Pen(new SolidColorBrush(Color.FromArgb(70, 40, 40, 45)), 1);

	private Geometry? _outline;

	public string? Texture { get; init; }

	public void Cut(Geometry outline)
	{
		_outline = outline;
		InvalidateVisual();
	}

	/// <summary>How large the piece of a word is, as a part of the largest one.</summary>
	public static Size SizeOf(int word)
	{
		var random = new Random(word);
		return new Size(0.86 + 0.14 * random.NextDouble(), 0.86 + 0.14 * random.NextDouble());
	}

	/// <param name="mirrored">The other side of the same piece.</param>
	/// <param name="origin">Where the coordinates of the control that uses the outline begin on the card.</param>
	public static Geometry Outline(int word, bool mirrored, Point origin = default)
	{
		var random = new Random(word);
		var width = HalfWidth * (0.86 + 0.14 * random.NextDouble());
		var height = HalfHeight * (0.86 + 0.14 * random.NextDouble());
		double Off(double by) => (random.NextDouble() * 2 - 1) * by;

		var corners = new (int X, int Y)[] { (1, 1), (-1, 1), (-1, -1), (1, -1) }
			.Select(sign => new Point(sign.X * width + Off(5), sign.Y * height + Off(5)))
			.ToArray();

		List<Point> points = [];
		for (var side = 0; side < corners.Length; side++)
		{
			var (from, to) = (corners[side], corners[(side + 1) % corners.Length]);
			var along = to - from;
			var across = new Vector(-along.Y, along.X) / Math.Sqrt(along.X * along.X + along.Y * along.Y);
			// Scissors go nearly straight, with a small kink wherever the blades were opened again.
			for (var step = 0; step < 6; step++)
				points.Add(from + along * (step / 6.0) + across * (step == 0 ? 0 : Off(1.6)));
		}

		var outline = new StreamGeometry();
		using var draw = outline.Open();
		Point Placed(Point point) => new Point(Middle.X + (mirrored ? -point.X : point.X), Middle.Y + point.Y) - origin;
		draw.BeginFigure(Placed(points[0]), isFilled: true);
		foreach (var point in points.Skip(1))
			draw.LineTo(Placed(point));
		draw.EndFigure(isClosed: true);
		return outline;
	}

	public override void Render(DrawingContext context)
	{
		if (_outline is null)
			return;

		context.DrawGeometry(new ImageBrush(Art.Load(Texture ?? Art.Toned("paper-sheet"))) { Stretch = Stretch.Fill }, Edge, _outline);
	}
}
