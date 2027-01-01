using VocabularyTrainer.Presentation.Settings;
using Avalonia;
using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.Presentation;
using VocabularyTrainer.Presentation.Resources;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace VocabularyTrainer.Ui.Training;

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
	private readonly Image _paper = Art.Picture(Art.CardFace, CardWidth, CardHeight);
	private readonly Image _back = Art.Picture(Art.BackPicture(CardBack.Classic), CardWidth, CardHeight);
	private readonly Border _sheen = new() { Width = BodyWidth, Height = BodyHeight, CornerRadius = new CornerRadius(20), IsHitTestVisible = false };
	// Cut paper takes the place of both printed sides.
	private readonly PaperScrap _faceScrap = new() { IsVisible = false };
	private readonly PaperScrap _backScrap = new() { IsVisible = false };
	private readonly Panel _reverse = new();
	private Geometry? _faceSheen;
	private Geometry? _backSheen;
	private readonly TextBlock _eyebrow = Art.Text("", 14, Brushes.Transparent);
	private readonly TextBlock _word = Art.Text("", 64, Brushes.Transparent, Art.Serif);
	private readonly TextBlock _hint = Art.Text(Strings.FlipHint, 14, Brushes.Transparent);
	// Every line of the answer; it scrolls when they do not fit the card.
	private readonly StackPanel _lines = new() { Spacing = 8 };
	private readonly ScrollViewer _answer = new() { Width = 420, Margin = new Thickness(0, 100, 0, 46), VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center, VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto };
	private readonly Viewbox _front;
	private readonly PronunciationControls _pronunciation = new() { HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 58, 52) };
	// What can be typed out on the side shown, in reading order.
	private readonly List<(TextBlock Block, string Text)> _written = [];
	private Pose _pose;
	// Set for a card shown straight on; true for its back.
	private bool? _flatBack;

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
		_word.TextWrapping = TextWrapping.Wrap;
		_front = new Viewbox
		{
			Child = _word,
			StretchDirection = StretchDirection.DownOnly,
			MaxWidth = 420,
			MaxHeight = 160,
			VerticalAlignment = VerticalAlignment.Center,
		};
		_answer.Content = _lines;
		_pronunciation.SpeakerClicked += () => SpeakerClicked?.Invoke();
		_pronunciation.ReplayClicked += () => ReplayClicked?.Invoke();

		_face.Children.AddRange([_paper, _faceScrap, _eyebrow, _front, _answer, _hint, _pronunciation]);
		_reverse.Children.AddRange([_back, _backScrap]);
		_body.Children.AddRange([_face, _reverse, _sheen]);
		Children.AddRange([_shadow, _body]);
	}

	public event Action? SpeakerClicked;
	public event Action? ReplayClicked;

	public void ShowPronunciation(PronunciationPlayback state) => _pronunciation.ShowState(state);

	/// <summary>Uses the editor's rendered face while keeping the deck's real back and flight geometry.</summary>
	internal void ShowEditor(RenderTargetBitmap editor, string back)
	{
		Wear(back);
		HasEditorFace = true;
		_face.Children.Clear();
		_face.Children.Add(new Image { Source = editor, Width = CardWidth, Height = CardHeight, Stretch = Stretch.Fill });
	}

	internal bool HasEditorFace { get; private set; }

	public string ShownText { get; private set; } = "";

	public bool ShowsAnswer { get; private set; }

	public void Show(WordDto word, bool answer)
	{
		ShowsAnswer = answer;
		Shown++;
		_word.Inlines?.Clear();
		_written.Clear();
		_front.IsVisible = !answer;
		_answer.IsVisible = answer;
		_hint.IsVisible = !answer;
		_eyebrow.Text = answer
			? Strings.Translation.ToUpper(System.Globalization.CultureInfo.CurrentCulture)
			: LanguageChoice.NameOf(word.LanguageCode).ToUpper(System.Globalization.CultureInfo.CurrentCulture);
		Wear(Art.BackOfDeck(word.DictionaryId), word.Id);
		// Typed sheets bring their own face, as cut paper does.
		var face = OnSheet ? Art.Toned("card-face-typewriter") : Art.FaceOfDeck(word.DictionaryId);
		_paper.Source = Art.Load(answer ? $"{face}-reverse" : face);
		var typed = Art.Typewriter || OnSheet;
		_word.Text = word.Value;
		_word.FontFamily = typed ? Art.Courier : Art.Serif;
		_word.FontWeight = typed ? FontWeight.Bold : FontWeight.Normal;
		var writing = OnScrap ? Art.PaperWriting : OnSheet ? Art.SheetWriting : Art.WritingOf(face);
		// The ink goes with the face, which may have changed since the card was made.
		(_word.Foreground, _, _eyebrow.Foreground, _hint.Foreground) = writing;
		_pronunciation.SetInk(_word.Foreground);
		_word.FontSize = word.Value.Length switch { <= 18 => 64, <= 40 => 46, <= 90 => 32, _ => 24 };
		_word.MaxWidth = word.Value.Length <= 18 ? double.PositiveInfinity : 420;
		ShownText = answer ? word.PrimaryTranslation : word.Value;
		if (answer)
			ShowLines(word, writing.Translation, writing.Label, _word.FontFamily);
		else
			_written.Add((_word, word.Value));
	}

	/// <summary>Counts the words shown, so that typing stops when another one has taken the sheet.</summary>
	public int Shown { get; private set; }

	public int Letters => _written.Sum(written => written.Text.Length);

	/// <summary>Shows the first letters only. The rest is there unseen, so that nothing moves as they arrive.</summary>
	public void Type(int letters)
	{
		foreach (var (block, text) in _written)
		{
			var count = Math.Clamp(letters, 0, text.Length);
			letters -= count;
			block.Inlines?.Clear();
			if (count == text.Length)
			{
				block.Text = text;
				continue;
			}

			block.Text = null;
			(block.Inlines ??= []).AddRange([new Run(text[..count]), new Run(text[count..]) { Foreground = Brushes.Transparent }]);
		}
	}

	/// <summary>The picture on the card's back.</summary>
	public string Back { get; private set; } = Art.BackPicture(CardBack.Classic);

	/// <summary>The word whose piece of paper this is, if the card is cut paper.</summary>
	public int Piece { get; private set; }

	private bool OnScrap => Back.StartsWith("card-back-paper", StringComparison.Ordinal);

	private bool OnSheet => Back.StartsWith("card-back-index", StringComparison.Ordinal);

	/// <summary>One side seen straight on, without table, shadow or the hint of what a click does: a preview.</summary>
	public void LieFlat(bool backUp)
	{
		_flatBack = backUp;
		_hint.IsVisible = _shadow.IsVisible = _sheen.IsVisible = false;
		Pose = _pose;
	}

	/// <summary>The size of the card against a printed one; only cut paper differs.</summary>
	public Size Proportions => OnScrap ? PaperScrap.SizeOf(Piece) : new Size(1, 1);

	public void Wear(string back, int piece = 0)
	{
		Back = back;
		_back.Source = Art.Load(back);
		Piece = piece;
		_back.IsVisible = _paper.IsVisible = !OnScrap;
		_backScrap.IsVisible = _faceScrap.IsVisible = OnScrap;
		_faceSheen = _backSheen = null;
		if (OnScrap)
		{
			_faceScrap.Cut(PaperScrap.Outline(piece, mirrored: true));
			_backScrap.Cut(PaperScrap.Outline(piece, mirrored: false));
			var corner = new Point((CardWidth - BodyWidth) / 2, (CardHeight - BodyHeight) / 2);
			_faceSheen = PaperScrap.Outline(piece, mirrored: true, corner);
			_backSheen = PaperScrap.Outline(piece, mirrored: false, corner);
		}
		// The shadow takes the size of the new piece at once.
		Pose = _pose;
	}

	/// <summary>Moves the lines of a long answer, as the mouse wheel does.</summary>
	public void Scroll(double by) => _answer.Offset = new Vector(0, Math.Clamp(_answer.Offset.Y + by, 0, Math.Max(0, _answer.Extent.Height - _answer.Viewport.Height)));

	private void ShowLines(WordDto word, IBrush translation, IBrush label, FontFamily font)
	{
		_lines.Children.Clear();
		_answer.Offset = default;
		var first = true;
		foreach (var entry in word.Translations.OrderBy(entry => entry.Kind))
		{
			var primary = first && entry.Kind == TranslationKind.Translation;
			first = false;
			var size = primary
				? entry.Text.Length switch { <= 24 => 44, <= 60 => 32, <= 160 => 23, _ => 18 }
				: entry.Kind == TranslationKind.Translation && entry.Text.Length <= 60 ? 24 : 18;
			var text = entry.Kind switch
			{
				TranslationKind.Explanation => $"{Strings.ExplanationLabel} — {entry.Text}",
				TranslationKind.Mnemonic => $"{Strings.MnemonicLabel} — {entry.Text}",
				_ => entry.Text,
			};
			var line = Art.Text(text, size, entry.Kind == TranslationKind.Translation ? translation : label, font);
			_written.Add((line, text));
			line.TextWrapping = TextWrapping.Wrap;
			line.MaxWidth = 405;
			_lines.Children.Add(line);
		}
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
			if (_flatBack is { } backUp)
			{
				_face.IsVisible = !backUp;
				_reverse.IsVisible = backUp;
				_body.RenderTransform = null;
				return;
			}

			var turned = Math.Cos(value.Spin * Math.PI / 180) < 0;
			_face.IsVisible = !turned;
			_reverse.IsVisible = turned;
			_sheen.Clip = turned ? _backSheen : _faceSheen;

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
			var (wide, tall) = (spread * Proportions.Width, spread * Proportions.Height);
			_shadow.RenderTransform = new MatrixTransform(Projection.Plane(
				(value.X + value.Lift * 0.45 + 3, value.Y + value.Lift * 0.5 + 5, 0),
				(right.X * wide, right.Y * wide, 0),
				(down.X * tall, down.Y * tall, 0)));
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
		var (light, glare) = Art.Night ? (Color.FromRgb(200, 200, 200), (byte)34) : (Color.FromRgb(255, 244, 214), (byte)105);
		_sheen.Background = new LinearGradientBrush
		{
			StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
			EndPoint = new RelativePoint(1, 0.45, RelativeUnit.Relative),
			GradientStops =
			[
				new GradientStop(Color.FromArgb(0, light.R, light.G, light.B), centre - 0.3),
				new GradientStop(Color.FromArgb(glare, light.R, light.G, light.B), centre),
				new GradientStop(Color.FromArgb(0, light.R, light.G, light.B), centre + 0.3),
			],
		};
	}
}
