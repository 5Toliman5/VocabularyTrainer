using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using VocabularyTrainer.Ui.Styling;
using VocabularyTrainer.Ui.Views;

namespace VocabularyTrainer.Ui.Training;

/// <summary>The same table picture and framing used by the training surface.</summary>
internal sealed class TableBackdrop : UserControl
{
	public const double ClothWidth = 1760;
	public const double ClothHeight = 1120;
	private readonly ScaleTransform _scale = new();

	public TableBackdrop()
	{
		var canvas = new Canvas { Width = 1440, Height = 900 };
		var cloth = Art.At(Art.Picture(Look.Current.Table, ClothWidth, ClothHeight), 720, 450, ClothWidth, ClothHeight);
		cloth.RenderTransform = _scale;
		canvas.Children.Add(cloth);
		RenderOptions.SetBitmapInterpolationMode(canvas, BitmapInterpolationMode.MediumQuality);
		Content = new Viewbox { Child = canvas, ClipToBounds = false, Margin = new Thickness(0, ShellView.BarSpace, 0, 0) };
		ClipToBounds = true;
		IsHitTestVisible = false;
		SizeChanged += (_, e) => _scale.ScaleX = _scale.ScaleY = Fit(e.NewSize);
	}

	public static double Fit(Size window)
	{
		var height = window.Height - ShellView.BarSpace;
		if (window.Width <= 0 || height <= 0) return 1;
		var scale = Math.Min(window.Width / 1440, height / 900);
		return Math.Max(1, Math.Max((window.Width + 2) / (scale * ClothWidth),
			(window.Height + ShellView.BarSpace + 2) / (scale * ClothHeight)));
	}
}
