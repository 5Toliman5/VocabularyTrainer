using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Transformation;

namespace VocabularyTrainer.Desktop.Training;

/// <summary>A button drawn by its content alone: it sinks when pressed and never takes the keyboard from the table.</summary>
public sealed class ChipButton : Button
{
	public ChipButton()
	{
		Focusable = false;
		Cursor = new Cursor(StandardCursorType.Hand);
		Padding = default;
		Transitions =
		[
			new TransformOperationsTransition { Property = RenderTransformProperty, Duration = TimeSpan.FromMilliseconds(160), Easing = new CubicEaseOut() },
			new DoubleTransition { Property = OpacityProperty, Duration = TimeSpan.FromMilliseconds(220) },
		];
		Template = new FuncControlTemplate<ChipButton>((button, _) => new ContentPresenter
		{
			Background = Brushes.Transparent,
			[!ContentPresenter.ContentProperty] = button[!ContentProperty],
		});
	}

	protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
	{
		base.OnPropertyChanged(change);
		if (change.Property == IsPressedProperty || change.Property == IsPointerOverProperty)
			RenderTransform = TransformOperations.Parse(IsPressed
				? "translate(0px, 3px) scale(0.95)"
				: IsPointerOver ? "translate(0px, -6px) scale(1.04)" : "translate(0px, 0px) scale(1)");
		if (change.Property == IsEnabledProperty)
			Opacity = IsEnabled ? 1 : 0.62;
	}

	// The margin around the chip's picture that its shadow spills into.
	private const double Spill = 30;

	/// <summary>Lies under the button, not inside it: the chip sinks and rises, its shadow stays on the cloth.</summary>
	public static Image Shadow(string image)
	{
		var shadow = Art.Picture(image + "-shadow", 150 + 2 * Spill, 140 + 2 * Spill);
		shadow.IsHitTestVisible = false;
		return shadow;
	}

	public static ChipButton Create(string image, string label, string key, Action click)
	{
		var content = new Canvas { Width = 150, Height = 182 };
		var picture = Art.Picture(image, 150, 140);
		var name = Art.Text(label, 17, Art.Ivory);
		var hint = Art.Text(key, 13, Art.Sage);
		content.Children.AddRange([picture, Art.At(name, 75, 144, 150, 24), Art.At(hint, 75, 165, 150, 18)]);
		var button = new ChipButton { Content = content };
		button.Click += (_, _) => click();
		return button;
	}
}
