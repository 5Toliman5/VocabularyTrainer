using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace VocabularyTrainer.Desktop.Training;

/// <summary>A face-down card that can be bent into an arch: narrow strips of its back, each a flat plane along the curve.</summary>
public sealed class BentCard : Panel
{
	private const int Strips = 10;
	private const double StripWidth = CardControl.CardWidth / Strips;

	private readonly Image[] _strips = new Image[Strips];

	public BentCard(string back)
	{
		Width = CardControl.CardWidth;
		Height = CardControl.CardHeight;
		Canvas.SetLeft(this, -CardControl.CardWidth / 2);
		Canvas.SetTop(this, -CardControl.CardHeight / 2);
		for (var i = 0; i < Strips; i++)
		{
			_strips[i] = Art.Picture(back, CardControl.CardWidth, CardControl.CardHeight);
			// A pixel of overlap, or the table shows through the joints.
			_strips[i].Clip = new RectangleGeometry(new Rect(i * StripWidth - 1, 0, StripWidth + 2, CardControl.CardHeight));
			Children.Add(_strips[i]);
		}
	}

	/// <summary>Bend is the angle of the arch in degrees; the two ends stay at height <paramref name="z"/>.</summary>
	public void Arch(double x, double y, double z, double scale, double bend)
	{
		var turn = Math.Max(0.5, bend) * Math.PI / 180;
		var radius = CardControl.CardWidth / turn;
		for (var i = 0; i < Strips; i++)
		{
			var along = (i + 0.5) * StripWidth - CardControl.CardWidth / 2;
			var (sin, cos) = Math.SinCos(along / radius);
			var height = radius * (cos - Math.Cos(turn / 2));
			// The strip's plane touches the arch at its middle and slopes with it.
			var centre = (x + (radius * sin - cos * along) * scale, y, z + (height + sin * along) * scale);
			_strips[i].RenderTransform = new MatrixTransform(Projection.Plane(centre, (cos * scale, 0, -sin * scale), (0, scale, 0)));
		}
	}
}
