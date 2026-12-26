using Avalonia.Controls;
using Avalonia.Media;

namespace VocabularyTrainer.Desktop.Training;

/// <summary>Two rendered halves turning about the screw in the middle of their pictures.</summary>
public sealed class ScissorsControl : Panel
{
	public const double Side = 300;
	public const double Resting = 13;
	// The margin around the picture that the blur of its shadow spills into.
	private const double Spill = 30;

	private readonly Image _lowerShadow = Shadow("scissors-lower-shadow");
	private readonly Image _upperShadow = Shadow("scissors-upper-shadow");
	private readonly Image _lower = Art.Picture(Art.Toned("scissors-lower"), Side, Side);
	private readonly Image _upper = Art.Picture(Art.Toned("scissors-upper"), Side, Side);
	private double _open = Resting;
	private (double X, double Y, double Z, double Angle, double Scale) _place;

	public ScissorsControl()
	{
		Width = Side;
		Height = Side;
		IsHitTestVisible = false;
		Canvas.SetLeft(this, -Side / 2);
		Canvas.SetTop(this, -Side / 2);
		Children.AddRange([_lowerShadow, _upperShadow, _lower, _upper]);
	}

	/// <summary>Degrees each half is turned away from closed.</summary>
	public double Open
	{
		get => _open;
		set
		{
			_open = value;
			Draw();
		}
	}

	public void Place(double x, double y, double z, double angle, double scale)
	{
		_place = (x, y, z, angle, scale);
		Draw();
	}

	private static Image Shadow(string name)
	{
		var picture = Art.Picture(name, Side + 2 * Spill, Side + 2 * Spill);
		Canvas.SetLeft(picture, -Spill);
		Canvas.SetTop(picture, -Spill);
		return picture;
	}

	private void Draw()
	{
		var (x, y, z, angle, scale) = _place;
		_lower.RenderTransform = new MatrixTransform(Projection.Flat(x, y, z, angle - _open, scale));
		_upper.RenderTransform = new MatrixTransform(Projection.Flat(x, y, z, angle + _open, scale));

		// The shadow stays on the cloth, down and right of the lamp's side; lifting the scissors draws it away.
		var (dx, dy) = (x + 9 + z * 0.5, y + 13 + z * 0.8);
		_lowerShadow.RenderTransform = new MatrixTransform(Projection.Flat(dx, dy, 0, angle - _open, scale));
		_upperShadow.RenderTransform = new MatrixTransform(Projection.Flat(dx, dy, 0, angle + _open, scale));
		_lowerShadow.Opacity = _upperShadow.Opacity = Math.Clamp(1 - z / 140, 0.45, 1);
	}
}
