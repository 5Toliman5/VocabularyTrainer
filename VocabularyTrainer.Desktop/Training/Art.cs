using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

namespace VocabularyTrainer.Desktop.Training;

internal static class Art
{
	private static readonly Dictionary<string, Bitmap> Cache = [];

	public static readonly IBrush Ivory = Brush.Parse("#fbf1d5");
	public static readonly IBrush Sage = Brush.Parse("#c4d6bd");
	public static readonly IBrush Ink = Brush.Parse("#2b1d10");
	public static readonly IBrush Gold = Brush.Parse("#e8c875");
	public static readonly FontFamily Serif = new("Georgia");

	public static Image Picture(string name, double width, double height) => new()
	{
		Source = Load(name),
		Width = width,
		Height = height,
		Stretch = Stretch.Fill,
	};

	public static TextBlock Text(string value, double size, IBrush brush, FontFamily? font = null) => new()
	{
		Text = value,
		FontSize = size,
		Foreground = brush,
		FontFamily = font ?? FontFamily.Default,
		TextAlignment = TextAlignment.Center,
		HorizontalAlignment = HorizontalAlignment.Center,
		IsHitTestVisible = false,
	};

	/// <summary>A small plate in the colours of the theme, so that writing reads on any part of the table.</summary>
	public static Border Plate(Control child, Thickness padding)
	{
		var look = Styling.Look.Current;
		return new Border
		{
			Child = child,
			Padding = padding,
			Background = Styling.Look.Brush(look.Plate),
			BorderBrush = Styling.Look.Brush(look.Edge),
			BorderThickness = new Thickness(1),
			CornerRadius = new CornerRadius(10),
			BoxShadow = BoxShadows.Parse("0 3 9 0 #60000000"),
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Center,
		};
	}

	// Places a control of a known size so that its centre lands on the point.
	public static T At<T>(T control, double x, double y, double width, double height) where T : Control
	{
		control.Width = width;
		control.Height = height;
		Canvas.SetLeft(control, x - width / 2);
		Canvas.SetTop(control, y - height / 2);
		return control;
	}

	/// <summary>The picture of the back the cards of a deck wear; the table in use says which.</summary>
	public static Func<int, string> BackOfDeck { get; set; } = _ => BackPicture(Settings.CardBack.Classic);

	public static string BackPicture(Settings.CardBack back) => Toned(back switch
	{
		Settings.CardBack.Midnight => "card-back-midnight",
		Settings.CardBack.Emerald => "card-back-emerald",
		Settings.CardBack.Chess => "card-back-chess",
		Settings.CardBack.Wheels => "card-back-wheels",
		Settings.CardBack.Rosette => "card-back-rosette",
		Settings.CardBack.Diamonds => "card-back-diamonds",
		Settings.CardBack.Gold => "card-back-gold",
		Settings.CardBack.Crown => "card-back-crown",
		Settings.CardBack.Compass => "card-back-compass",
		Settings.CardBack.Cube => "card-back-cube",
		Settings.CardBack.Stairs => "card-back-stairs",
		Settings.CardBack.Paper => "card-back-paper",
		Settings.CardBack.Sheets => "card-back-index",
		_ => "card-back",
	});

	/// <summary>The picture of the chosen card face; its translation side adds "-reverse".</summary>
	public static string CardFace { get; set; } = "card-face-medallions";

	/// <summary>The night table is for the least light: whatever lies on it is grey and dim.</summary>
	public static bool Night => Styling.Look.Current.Theme == Settings.TableTheme.Night;

	private static bool Evening => Styling.Look.Current.Theme == Settings.TableTheme.Evening;

	/// <summary>On the typewriter table words are typed, whatever they are typed on.</summary>
	public static bool Typewriter => Styling.Look.Current.Theme == Settings.TableTheme.Typewriter;

	/// <summary>What typed words are written in.</summary>
	public static FontFamily Courier { get; } = new("Courier New");

	/// <summary>The copy of a picture that suits the light: grey at night, muted in the evening; see casino.py.</summary>
	public static string Toned(string name) => Night ? $"{name}-night" : Evening ? $"{name}-evening" : name;

	/// <summary>The face on the table: the chosen one, muted in the evening, but graphite at night.</summary>
	public static string FaceOnTable(Settings.CardFace face) => Night ? "card-face-night" : Toned(FacePicture(face));

	public static string FacePicture(Settings.CardFace face) => face switch
	{
		Settings.CardFace.Silver => "card-face-silver",
		Settings.CardFace.Blueprint => "card-face-blueprint",
		Settings.CardFace.Royal => "card-face-royal",
		Settings.CardFace.Parchment => "card-face",
		_ => "card-face-medallions",
	};

	/// <summary>The colours of the writing on the chosen face, as the WinForms client has them.</summary>
	public static (IBrush Word, IBrush Translation, IBrush Label, IBrush Hint) Writing => CardFace.Replace("-evening", "") switch
	{
		"card-face-silver" => Colours("1a2230", "683a08", "303a4c"),
		"card-face-blueprint" => Colours("eef6ff", "ffde80", "c4def8"),
		"card-face-royal" => Colours("fceac0", "ffd480", "eccc8e"),
		"card-face-night" => Colours("c4c4c4", "c4c4c4", "8c8c8c"),
		"card-face-medallions" => Colours("2b1d10", "2b1d10", "8a6826"),
		_ => Colours("30261e", "7a241e", "685034"),
	};

	private static (IBrush, IBrush, IBrush, IBrush) Colours(string word, string translation, string label) =>
		(Brush.Parse($"#{word}"), Brush.Parse($"#{translation}"), Brush.Parse($"#{label}"), Brush.Parse($"#b0{word}"));

	/// <summary>The ink on cut paper, which has no printed face whatever was chosen for the others.</summary>
	public static (IBrush Word, IBrush Translation, IBrush Label, IBrush Hint) PaperWriting => Night
		? Colours("101010", "161616", "262626")
		: Colours("1f2126", "173a8a", "5c5e66");

	/// <summary>The ink on a typed sheet, which comes with its own face: black ribbon, and red for what the word means.</summary>
	public static (IBrush Word, IBrush Translation, IBrush Label, IBrush Hint) SheetWriting => Night
		? Colours("101010", "161616", "262626")
		: Colours("1d1a17", "96241c", "6b5c43");

	// Decoding on first use would stall the movement that needed the picture.
	public static void Preload(params string[] names)
	{
		foreach (var name in names)
			Load(name);
	}

	public static Bitmap Load(string name)
	{
		if (!Cache.TryGetValue(name, out var bitmap))
		{
			using var stream = Open(name);
			Cache[name] = bitmap = new Bitmap(stream);
		}

		return bitmap;
	}

	/// <summary>A small copy for a picture shown small: several tables at full size would take most of the video memory cache.</summary>
	public static Bitmap Thumbnail(string name, int width)
	{
		var key = $"{name}@{width}";
		if (!Cache.TryGetValue(key, out var bitmap))
		{
			using var stream = Open(name);
			Cache[key] = bitmap = Bitmap.DecodeToWidth(stream, width);
		}

		return bitmap;
	}

	private static Stream Open(string name)
	{
		var extension = name.StartsWith("table", StringComparison.Ordinal)
			? "jpg"
			: "png";
		return AssetLoader.Open(new Uri($"avares://VocabularyTrainer.Desktop/Assets/{name}.{extension}"));
	}
}
