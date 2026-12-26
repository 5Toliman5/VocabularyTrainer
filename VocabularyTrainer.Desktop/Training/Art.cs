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

	// Places a control of a known size so that its centre lands on the point.
	public static T At<T>(T control, double x, double y, double width, double height) where T : Control
	{
		control.Width = width;
		control.Height = height;
		Canvas.SetLeft(control, x - width / 2);
		Canvas.SetTop(control, y - height / 2);
		return control;
	}

	// Decoding on first use would stall the movement that needed the picture.
	public static void Preload()
	{
		foreach (var name in new[] { "table", "card-face", "card-face-reverse", "card-back", "shadow", "deck-full", "deck-half", "deck-last", "scissors-lower", "scissors-upper", "chip-back", "chip-flip", "chip-good" })
			Load(name);
	}

	public static Bitmap Load(string name)
	{
		if (!Cache.TryGetValue(name, out var bitmap))
		{
			var extension = name == "table"
				? "jpg"
				: "png";
			using var stream = AssetLoader.Open(new Uri($"avares://VocabularyTrainer.Desktop/Assets/{name}.{extension}"));
			Cache[name] = bitmap = new Bitmap(stream);
		}

		return bitmap;
	}
}
