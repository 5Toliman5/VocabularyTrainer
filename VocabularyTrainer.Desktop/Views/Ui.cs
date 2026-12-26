using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Transformation;
using Avalonia.Animation;
using VocabularyTrainer.Desktop.Styling;
using VocabularyTrainer.Desktop.Training;

namespace VocabularyTrainer.Desktop.Views;

public enum ButtonKind { Primary, Secondary, Danger, Quiet }

/// <summary>The club's controls, built the same way on every screen.</summary>
internal static class Ui
{
	public static TextBlock Text(string value, double size = 15, Color? color = null, bool serif = false, bool wrap = false)
	{
		var text = new TextBlock
		{
			Text = value,
			FontSize = size,
			Foreground = Look.Brush(color ?? Look.Current.Ink),
			TextWrapping = wrap ? TextWrapping.Wrap : TextWrapping.NoWrap,
			TextTrimming = wrap ? TextTrimming.None : TextTrimming.CharacterEllipsis,
		};
		if (serif)
			text.FontFamily = Look.Serif;
		return text;
	}

	/// <summary>A hint on hover.</summary>
	public static T Tip<T>(T control, string tip) where T : Control
	{
		ToolTip.SetTip(control, tip);
		return control;
	}

	public static TextBlock Muted(string value, double size = 13, bool wrap = false) => Text(value, size, Look.Current.Muted, wrap: wrap);

	public static TextBlock Heading(string value, double size = 30) => Text(value, size, serif: true);

	public static Button Button(string text, Action click, ButtonKind kind = ButtonKind.Secondary, string? name = null) =>
		Button(Text(text, 15, Foreground(kind)), click, kind, name ?? text);

	public static Button Button(Control content, Action click, ButtonKind kind, string name)
	{
		var look = Look.Current;
		var background = kind switch
		{
			ButtonKind.Primary => look.Accent,
			ButtonKind.Danger => Color.Parse(Art.Night ? "#3d2a2a" : "#8d2430"),
			ButtonKind.Quiet => Colors.Transparent,
			_ => look.Raised,
		};
		var button = new Button
		{
			Content = content,
			Cursor = new Cursor(StandardCursorType.Hand),
			MinHeight = 40,
			Padding = new Thickness(18, 8),
			HorizontalContentAlignment = HorizontalAlignment.Center,
			VerticalContentAlignment = VerticalAlignment.Center,
			Background = Look.Brush(background),
			BorderBrush = Look.Brush(kind == ButtonKind.Quiet ? Colors.Transparent : look.Edge),
			BorderThickness = new Thickness(1),
			CornerRadius = new CornerRadius(10),
			Template = Surface,
			Transitions = [new TransformOperationsTransition { Property = Visual.RenderTransformProperty, Duration = TimeSpan.FromMilliseconds(120) }],
		};
		Avalonia.Automation.AutomationProperties.SetName(button, name);
		button.Click += (_, _) => click();
		button.PropertyChanged += (_, change) =>
		{
			if (change.Property == Avalonia.Controls.Button.IsPointerOverProperty || change.Property == Avalonia.Controls.Button.IsPressedProperty)
				button.RenderTransform = Shift(button, button.IsPressed ? 1 : button.IsPointerOver ? -2 : 0);
			if (change.Property == InputElement.IsEnabledProperty)
				button.Opacity = button.IsEnabled ? 1 : 0.45;
			if (change.Property == InputElement.IsKeyboardFocusWithinProperty)
				button.BorderThickness = new Thickness(button.IsKeyboardFocusWithin ? 2 : 1);
		};
		return button;
	}

	/// <summary>
	/// For a button that carries a picture: it rises at once. Gliding would draw the picture between
	/// pixels on the way, and its fine lines would crawl.
	/// </summary>
	public static void KeepPicturesSharp(Button button) => button.Transitions = null;

	// Whole pixels of the screen, so that at 125 % scaling what is lifted looks exactly as it did.
	private static TransformOperations Shift(Visual visual, double by)
	{
		var scaling = TopLevel.GetTopLevel(visual)?.RenderScaling ?? 1;
		var shift = TransformOperations.CreateBuilder(1);
		shift.AppendTranslate(0, Math.Round(by * scaling) / scaling);
		return shift.Build();
	}

	// A plain surface in place of the Fluent template, so that hover does not repaint the material.
	private static FuncControlTemplate<Button> Surface { get; } = new((button, _) => new ContentPresenter
	{
		[!ContentPresenter.BackgroundProperty] = button[!Avalonia.Controls.Button.BackgroundProperty],
		[!ContentPresenter.BorderBrushProperty] = button[!Avalonia.Controls.Button.BorderBrushProperty],
		[!ContentPresenter.BorderThicknessProperty] = button[!Avalonia.Controls.Button.BorderThicknessProperty],
		[!ContentPresenter.CornerRadiusProperty] = button[!Avalonia.Controls.Button.CornerRadiusProperty],
		[!ContentPresenter.PaddingProperty] = button[!Avalonia.Controls.Button.PaddingProperty],
		[!ContentPresenter.ContentProperty] = button[!ContentControl.ContentProperty],
		[!ContentPresenter.HorizontalContentAlignmentProperty] = button[!ContentControl.HorizontalContentAlignmentProperty],
		[!ContentPresenter.VerticalContentAlignmentProperty] = button[!ContentControl.VerticalContentAlignmentProperty],
	});

	public static Color Foreground(ButtonKind kind) => kind switch
	{
		ButtonKind.Primary => Look.Current.OnAccent,
		ButtonKind.Danger => Color.Parse(Art.Night ? "#c4b4b2" : "#fff1e6"),
		_ => Look.Current.Ink,
	};

	public static Border Panel(Control child, double padding = 20) => new()
	{
		Child = child,
		Padding = new Thickness(padding),
		Background = Look.Brush(Look.Current.Panel),
		BorderBrush = Look.Brush(Look.Current.Edge),
		BorderThickness = new Thickness(1),
		CornerRadius = new CornerRadius(16),
		BoxShadow = BoxShadows.Parse("0 14 34 0 #80000000"),
	};

	public static StackPanel Column(double spacing, params Control[] children)
	{
		var panel = new StackPanel { Spacing = spacing };
		panel.Children.AddRange(children);
		return panel;
	}

	public static StackPanel Row(double spacing, params Control[] children)
	{
		var panel = Column(spacing, children);
		panel.Orientation = Orientation.Horizontal;
		return panel;
	}

	public static WrapPanel Wrap(double spacing, params Control[] children)
	{
		var panel = new WrapPanel { ItemSpacing = spacing, LineSpacing = spacing };
		panel.Children.AddRange(children);
		return panel;
	}

	/// <summary>A grid from a definition such as "Auto,*" with the children put in order.</summary>
	public static Grid Rows(string definition, params Control[] children)
	{
		var grid = new Grid { RowDefinitions = RowDefinitions.Parse(definition) };
		for (var i = 0; i < children.Length; i++)
		{
			Grid.SetRow(children[i], i);
			grid.Children.Add(children[i]);
		}

		return grid;
	}

	public static Grid Columns(string definition, double spacing, params Control[] children)
	{
		var grid = new Grid { ColumnDefinitions = ColumnDefinitions.Parse(definition), ColumnSpacing = spacing };
		for (var i = 0; i < children.Length; i++)
		{
			Grid.SetColumn(children[i], i);
			grid.Children.Add(children[i]);
		}

		return grid;
	}

	public static StackPanel Field(string label, Control control)
	{
		Avalonia.Automation.AutomationProperties.SetName(control, label);
		return Column(5, Muted(label), control);
	}

	public static TextBox Input(object source, string path, string? placeholder = null, int maxLength = 0)
	{
		var box = new TextBox { PlaceholderText = placeholder, MaxLength = maxLength, MinHeight = 38 };
		TwoWay(box, TextBox.TextProperty, source, path);
		return box;
	}

	public static TextBox Password(object source, string path, string? placeholder = null)
	{
		var box = Input(source, path, placeholder, 128);
		box.PasswordChar = '•';
		return box;
	}

	public static void TwoWay(Control control, AvaloniaProperty property, object source, string path) =>
		control.Bind(property, new ReflectionBinding(path) { Source = source, Mode = BindingMode.TwoWay, UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged });
}

/// <summary>Redraws from its model while it is on screen or merely hidden; stops once taken out of the tree.</summary>
internal abstract class ScreenView : UserControl
{
	private readonly List<INotifyPropertyChanged> _sources = [];

	protected void Watch(params INotifyPropertyChanged[] sources) => _sources.AddRange(sources);

	/// <summary><paramref name="property"/> is null when everything has to be drawn.</summary>
	protected abstract void Render(string? property);

	protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
	{
		base.OnAttachedToVisualTree(e);
		foreach (var source in _sources)
			source.PropertyChanged += OnSourceChanged;
		Render(null);
	}

	protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
	{
		foreach (var source in _sources)
			source.PropertyChanged -= OnSourceChanged;
		base.OnDetachedFromVisualTree(e);
	}

	private void OnSourceChanged(object? sender, PropertyChangedEventArgs e) => Render(e.PropertyName);
}
