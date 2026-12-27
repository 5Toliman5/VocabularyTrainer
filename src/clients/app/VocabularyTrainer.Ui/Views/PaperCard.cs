using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using VocabularyTrainer.Ui.Training;

namespace VocabularyTrainer.Ui.Views;

/// <summary>
/// A card of any size in the chosen face, lying on another one. The face is cut in nine: its corners
/// keep their shape and only the plain stretches between them grow.
/// </summary>
internal sealed class PaperCard : Control
{
	public string? Face { get; init; }
	public bool PlainSheet { get; init; }

	// Of the 520×350 face: the corner that holds its ornament.
	private const double Corner = 80;
	private const double CornerDrawn = 64;

	protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
	{
		base.OnAttachedToVisualTree(e);
		RenderOptions.SetBitmapInterpolationMode(this, BitmapInterpolationMode.HighQuality);
	}

	public override void Render(DrawingContext context)
	{
		var face = Art.Load(Face ?? Art.CardFace);
		var area = new Rect(Bounds.Size);
		var shadow = Art.Load("shadow");
		using (context.PushOpacity(0.7))
			Nine(context, shadow, area.Inflate(18).Translate(new Vector(6, 10)), shadow.Size.Width * 100 / 640, 64);

		// The card underneath, a little askew.
		using (context.PushTransform(Matrix.CreateTranslation(-area.Center.X, -area.Center.Y)
			* Matrix.CreateRotation(-0.012)
			* Matrix.CreateTranslation(area.Center.X - 3, area.Center.Y + 5)))
			Nine(context, face, area, face.Size.Width * Corner / 520, CornerDrawn, PlainSheet);

		Nine(context, face, area, face.Size.Width * Corner / 520, CornerDrawn, PlainSheet);
	}

	private static void Nine(DrawingContext context, Bitmap image, Rect into, double corner, double drawn, bool plainSheet = false)
	{
		drawn = Math.Min(drawn, Math.Min(into.Width, into.Height) / 2);
		double[] from = [0, corner, image.Size.Width - corner, image.Size.Width];
		double[] down = [0, corner, image.Size.Height - corner, image.Size.Height];
		double[] x = [into.Left, into.Left + drawn, into.Right - drawn, into.Right];
		double[] y = [into.Top, into.Top + drawn, into.Bottom - drawn, into.Bottom];
		for (var row = 0; row < 3; row++)
		{
			for (var column = 0; column < 3; column++)
			{
				// The sheet's printed rule is just below the top corners.
				var sourceTop = plainSheet && row == 1 ? image.Size.Height * 0.32 : down[row];
				context.DrawImage(image,
					new Rect(from[column], sourceTop, from[column + 1] - from[column], down[row + 1] - sourceTop),
					new Rect(x[column], y[row], x[column + 1] - x[column], y[row + 1] - y[row]));
			}
		}
	}
}
