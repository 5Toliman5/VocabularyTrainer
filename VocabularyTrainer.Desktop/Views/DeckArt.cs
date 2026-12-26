using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using VocabularyTrainer.Desktop.Settings;
using VocabularyTrainer.Desktop.Styling;
using VocabularyTrainer.Desktop.Training;

namespace VocabularyTrainer.Desktop.Views;

/// <summary>A rendered stack wearing the deck's back, with a paper band in the deck's colour that bears its name.</summary>
internal static class DeckArt
{
	// The part of the 340×260 render that holds the deck and its shadow.
	private const double Left = 40, Top = 40, Width = 264, Height = 184;

	private static readonly Dictionary<(string, Color), Bitmap> Bands = [];

	public static Control Stack(Color colour, long count, string name, CardBack back, double width = double.NaN)
	{
		var size = count switch { > 40 => "full", > 8 => "half", _ => "last" };
		var canvas = new Canvas { Width = Width, Height = Height };

		var deck = Art.Picture(Art.BackPicture(back).Replace("card-back", $"deck-{size}"), 340, 260);
		// An empty deck is only the place where one would lie.
		deck.Opacity = count > 0 ? 1 : 0.35;
		var band = new Image { Source = Band($"band-{size}", colour), Width = 340, Height = 260 };
		foreach (var picture in new[] { deck, band })
		{
			RenderOptions.SetBitmapInterpolationMode(picture, BitmapInterpolationMode.HighQuality);
			Canvas.SetLeft(picture, -Left);
			Canvas.SetTop(picture, -Top);
			canvas.Children.Add(picture);
		}

		var label = Art.Text(name, 19, new SolidColorBrush(Color.Parse(Art.Night ? "#c4c4c4" : "#fff6e0")), Art.Serif);
		label.TextTrimming = TextTrimming.CharacterEllipsis;
		label.FontWeight = FontWeight.SemiBold;
		var holder = new Border
		{
			Width = 196,
			Height = 30,
			Child = label,
			RenderTransform = new RotateTransform(-5.5),
			IsHitTestVisible = false,
		};
		label.VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center;
		// The band's middle rises with the stack under it.
		var lift = size switch { "full" => 0, "half" => 9, _ => 14 };
		Canvas.SetLeft(holder, 164 - Left - 98);
		Canvas.SetTop(holder, 112 - Top - 15 + lift);
		canvas.Children.Add(holder);

		return new Viewbox { Child = canvas, Width = width };
	}

	// The band is rendered white; its paper takes the colour and the gold rules stay gold.
	private static Bitmap Band(string name, Color colour)
	{
		if (Art.Night)
		{
			var shade = (byte)((colour.R * 0.3 + colour.G * 0.59 + colour.B * 0.11) * 0.6);
			colour = Color.FromRgb(shade, shade, shade);
		}

		var evening = Look.Current.Theme == TableTheme.Evening;
		if (evening)
			colour = Color.FromRgb((byte)(colour.R * 0.72), (byte)(colour.G * 0.72), (byte)(colour.B * 0.72));

		if (Bands.TryGetValue((name, colour), out var tinted))
			return tinted;

		var source = Art.Load(name);
		var size = source.PixelSize;
		var stride = size.Width * 4;
		var pixels = new byte[stride * size.Height];
		var pinned = GCHandle.Alloc(pixels, GCHandleType.Pinned);
		source.CopyPixels(new PixelRect(size), pinned.AddrOfPinnedObject(), pixels.Length, stride);
		pinned.Free();

		var format = source.Format ?? PixelFormat.Bgra8888;
		var (red, blue) = format == PixelFormat.Rgba8888 ? (0, 2) : (2, 0);
		for (var i = 0; i < pixels.Length; i += 4)
		{
			var (r, g, b, a) = (pixels[i + red], pixels[i + 1], pixels[i + blue], pixels[i + 3]);
			var gold = b < r * 0.62;
			if (gold && !Art.Night)
				continue;

			var light = (r + g + b) / 3.0 / 210;
			pixels[i + red] = (byte)Math.Min(a, colour.R * light);
			pixels[i + 1] = (byte)Math.Min(a, colour.G * light);
			pixels[i + blue] = (byte)Math.Min(a, colour.B * light);
		}

		var result = new WriteableBitmap(size, new Vector(96, 96), format, AlphaFormat.Premul);
		using (var locked = result.Lock())
			for (var y = 0; y < size.Height; y++)
				Marshal.Copy(pixels, y * stride, locked.Address + y * locked.RowBytes, stride);

		return Bands[(name, colour)] = result;
	}
}
