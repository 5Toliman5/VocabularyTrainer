using Avalonia;

namespace VocabularyTrainer.Desktop.Training;

/// <summary>
/// The camera of someone sitting at the table. Table points are in design pixels on a 1440×900 cloth
/// (X right, Y towards the viewer, Z up); design/blender/casino.py renders with the same numbers.
/// </summary>
public static class Projection
{
	public const double CentreX = 720;
	public const double CentreY = 450;
	public const double Distance = 2000;
	public const double LeanDegrees = 32;

	private static readonly double Sin = Math.Sin(LeanDegrees * Math.PI / 180);
	private static readonly double Cos = Math.Cos(LeanDegrees * Math.PI / 180);

	/// <summary>From a point in the room towards the eye of the viewer.</summary>
	public static (double X, double Y, double Z) TowardsEye(double x, double y, double z) =>
		(CentreX - x, Distance * Sin + CentreY - y, Distance * Cos - z);

	public static Point Screen(double x, double y, double z = 0)
	{
		var (px, py) = (x - CentreX, y - CentreY);
		var depth = 1 - (py * Sin + z * Cos) / Distance;
		return new Point(CentreX + px / depth, CentreY + (py * Cos - z * Sin) / depth);
	}

	/// <summary>The table point at height <paramref name="z"/> that the screen point shows.</summary>
	public static Point Table(Point screen, double z = 0)
	{
		var (dx, dy) = (screen.X - CentreX, screen.Y - CentreY);
		var y = (dy * (1 - z * Cos / Distance) + z * Sin) / (Cos + dy * Sin / Distance);
		var depth = 1 - (y * Sin + z * Cos) / Distance;
		return new Point(CentreX + dx * depth, CentreY + y);
	}

	/// <summary>
	/// Maps a flat picture, measured from its centre, onto a plane in the room:
	/// <paramref name="right"/> and <paramref name="down"/> are where one pixel of it leads.
	/// </summary>
	public static Matrix Plane((double X, double Y, double Z) centre, (double X, double Y, double Z) right, (double X, double Y, double Z) down)
	{
		(double X, double Y, double W) Column((double X, double Y, double Z) v, double px, double py, double one)
		{
			var w = one - (v.Y * Sin + v.Z * Cos) / Distance;
			return (CentreX * w + px, CentreY * w + py, w);
		}

		var u = Column(right, right.X, right.Y * Cos - right.Z * Sin, 0);
		var d = Column(down, down.X, down.Y * Cos - down.Z * Sin, 0);
		var (x, y) = (centre.X - CentreX, centre.Y - CentreY);
		var o = Column((x, y, centre.Z), x, y * Cos - centre.Z * Sin, 1);
		return new Matrix(u.X, u.Y, u.W, d.X, d.Y, d.W, o.X, o.Y, o.W);
	}

	/// <summary>A picture lying on the table, or level above it.</summary>
	public static Matrix Flat(double x, double y, double z, double degrees, double scale)
	{
		var (sin, cos) = Math.SinCos(degrees * Math.PI / 180);
		return Plane((x, y, z), (cos * scale, sin * scale, 0), (-sin * scale, cos * scale, 0));
	}
}
