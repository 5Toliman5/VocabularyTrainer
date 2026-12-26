using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace VocabularyTrainer.Desktop.Training;

/// <summary>
/// Where a card is. Spin turns it over around its vertical axis (0 face up, 180 face down),
/// the tilts lean it in space, and lift is its height above the table.
/// </summary>
public readonly record struct Pose(double X, double Y, double Angle, double Scale, double Spin = 0, double TiltX = 0, double TiltY = 0, double Lift = 8, double Diagonal = 0)
{
	public static Pose Between(Pose from, Pose to, double t) => new(
		Lerp(from.X, to.X, t),
		Lerp(from.Y, to.Y, t),
		Lerp(from.Angle, to.Angle, t),
		Lerp(from.Scale, to.Scale, t),
		Lerp(from.Spin, to.Spin, t),
		Lerp(from.TiltX, to.TiltX, t),
		Lerp(from.TiltY, to.TiltY, t),
		Lerp(from.Lift, to.Lift, t),
		Lerp(from.Diagonal, to.Diagonal, t));

	private static double Lerp(double a, double b, double t) => a + (b - a) * t;
}

public sealed class CardControl : Panel
{
	public const double CardWidth = 520;
	public const double CardHeight = 350;

	/// <summary>How far the card being read is raised towards the reader, in degrees.</summary>
	public const double ReadingTilt = 23;

	// The card inside the texture, without its transparent margin.
	private const double BodyWidth = 500;
	private const double BodyHeight = 330;
	private static readonly double Hypotenuse = Math.Sqrt(BodyWidth * BodyWidth + BodyHeight * BodyHeight);

	private readonly Image _shadow = Art.Picture("shadow", 640, 470);
	private readonly Panel _body = new() { Width = CardWidth, Height = CardHeight };
	private readonly Panel _face = new();
	private readonly Image _paper = Art.Picture("card-face", CardWidth, CardHeight);
	private readonly Image _back = Art.Picture("card-back", CardWidth, CardHeight);
	private readonly Border _sheen = new() { Width = BodyWidth, Height = BodyHeight, CornerRadius = new CornerRadius(20) };
	private readonly TextBlock _eyebrow = Art.Text("", 14, Brush.Parse("#9a762f"));
	private readonly TextBlock _word = Art.Text("", 64, Art.Ink, Art.Serif);
	private readonly TextBlock _hint = Art.Text(Strings.FlipHint, 14, Brush.Parse("#802b1d10"));
	private Pose _pose;

	public CardControl()
	{
		Width = CardWidth;
		Height = CardHeight;
		Canvas.SetLeft(this, -CardWidth / 2);
		Canvas.SetTop(this, -CardHeight / 2);

		_eyebrow.LetterSpacing = 6;
		_eyebrow.Margin = new Thickness(0, 70, 0, 0);
		_eyebrow.VerticalAlignment = VerticalAlignment.Top;
		_hint.Margin = new Thickness(0, 0, 0, 58);
		_hint.VerticalAlignment = VerticalAlignment.Bottom;
		var word = new Viewbox
		{
			Child = _word,
			StretchDirection = StretchDirection.DownOnly,
			MaxWidth = 410,
			VerticalAlignment = VerticalAlignment.Center,
		};

		_face.Children.AddRange([_paper, _eyebrow, word, _hint]);
		_body.Children.AddRange([_face, _back, _sheen]);
		Children.AddRange([_shadow, _body]);
	}

	public string ShownText => _word.Text ?? "";

	public void Show(Word word, bool translation)
	{
		_word.Text = translation
			? word.Translation
			: word.Value;
		_eyebrow.Text = translation
			? Strings.Translation
			: Strings.Word;
		_hint.IsVisible = !translation;
		_paper.Source = Art.Load(translation
			? "card-face-reverse"
			: "card-face");
	}

	/// <summary>
	/// The turn about the diagonal at which the card stands edge-on to the viewer. The viewer looks
	/// from an angle, so it is not 90°; sides are swapped there, or the text would show mirrored.
	/// </summary>
	public static double EdgeAngle(Pose pose)
	{
		var (sinX, cosX) = Math.SinCos(pose.TiltX * Math.PI / 180);
		var (sinZ, cosZ) = Math.SinCos(pose.Angle * Math.PI / 180);
		var eye = Projection.TowardsEye(pose.X, pose.Y, pose.Lift);

		double Seen(double x, double y, double z)
		{
			(y, z) = (y * cosX + z * sinX, z * cosX - y * sinX);
			return (x * cosZ - y * sinZ) * eye.X + (x * sinZ + y * cosZ) * eye.Y + z * eye.Z;
		}

		// The face's normal during the turn is cos·(0,0,1) + sin·(axis × (0,0,1)).
		var (kx, ky) = (BodyWidth / Hypotenuse, -BodyHeight / Hypotenuse);
		var angle = Math.Atan2(-Seen(0, 0, 1), Seen(ky, -kx, 0)) * 180 / Math.PI;
		return (angle + 180) % 180;
	}

	/// <summary>Off for cards resting on other cards: their shadows would pile up into a black blot.</summary>
	public bool CastsShadow
	{
		set => _shadow.IsVisible = value;
	}

	/// <summary>Keeps only the left or the right half, for a card that has been cut.</summary>
	public void Cut(bool left) => _body.Clip = new RectangleGeometry(new Rect(left
		? 0
		: CardWidth / 2, 0, CardWidth / 2, CardHeight));

	public Pose Pose
	{
		get => _pose;
		set
		{
			_pose = value;
			var turned = Math.Cos(value.Spin * Math.PI / 180) < 0;
			_face.IsVisible = !turned;
			_back.IsVisible = turned;

			// Past the edge the other side is shown, unmirrored.
			var spin = turned
				? value.Spin - Math.CopySign(180, value.Spin)
				: value.Spin;
			var (sinD, cosD) = Math.SinCos(value.Diagonal * Math.PI / 180);
			var (sinX, cosX) = Math.SinCos(value.TiltX * Math.PI / 180);
			var (sinY, cosY) = Math.SinCos((spin + value.TiltY) * Math.PI / 180);
			var (sinZ, cosZ) = Math.SinCos(value.Angle * Math.PI / 180);

			// One pixel of the card after the turn about its diagonal, then about its sides, then on the table.
			(double X, double Y, double Z) Turned(double x, double y)
			{
				var (kx, ky) = (BodyWidth / Hypotenuse, -BodyHeight / Hypotenuse);
				var along = (kx * x + ky * y) * (1 - cosD);
				var (px, py, pz) = (x * cosD + kx * along, y * cosD + ky * along, (kx * y - ky * x) * sinD);
				(py, pz) = (py * cosX + pz * sinX, pz * cosX - py * sinX);
				(px, pz) = (px * cosY - pz * sinY, px * sinY + pz * cosY);
				return (px * cosZ - py * sinZ, px * sinZ + py * cosZ, pz);
			}

			var right = Turned(1, 0);
			var down = Turned(0, 1);
			var size = value.Scale * (1 + value.Lift * 0.0006);
			_body.RenderTransform = new MatrixTransform(Projection.Plane(
				(value.X, value.Y, value.Lift),
				(right.X * size, right.Y * size, right.Z * size),
				(down.X * size, down.Y * size, down.Z * size)));

			// The shadow lies on the cloth: it slides away from the lamp, spreads and fades as the card rises.
			var spread = value.Scale * (1 + value.Lift * 0.003);
			_shadow.RenderTransform = new MatrixTransform(Projection.Plane(
				(value.X + value.Lift * 0.45 + 3, value.Y + value.Lift * 0.5 + 5, 0),
				(right.X * spread, right.Y * spread, 0),
				(down.X * spread, down.Y * spread, 0)));
			_shadow.Opacity = Math.Clamp(0.8 - value.Lift * 0.003, 0.3, 0.8);

			ShowSheen(value, spin);
		}
	}

	// A band of lamp light sliding over the card as it turns and leans.
	private void ShowSheen(Pose pose, double spin)
	{
		var strength = Math.Min(1, (Math.Abs(spin) + Math.Abs(pose.Diagonal) + Math.Max(0, Math.Abs(pose.TiltX - ReadingTilt) - ReadingTilt) * 3 + Math.Abs(pose.TiltY) * 3) / 45);
		_sheen.IsVisible = strength > 0.02;
		if (!_sheen.IsVisible)
			return;

		var centre = Math.Clamp(0.5 - (spin + pose.Diagonal + pose.TiltY * 4) / 90 + (pose.TiltX - ReadingTilt) / 30, -0.2, 1.2);
		_sheen.Opacity = strength;
		_sheen.Background = new LinearGradientBrush
		{
			StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
			EndPoint = new RelativePoint(1, 0.45, RelativeUnit.Relative),
			GradientStops =
			[
				new GradientStop(Color.FromArgb(0, 255, 244, 214), centre - 0.3),
				new GradientStop(Color.FromArgb(105, 255, 244, 214), centre),
				new GradientStop(Color.FromArgb(0, 255, 244, 214), centre + 0.3),
			],
		};
	}
}
