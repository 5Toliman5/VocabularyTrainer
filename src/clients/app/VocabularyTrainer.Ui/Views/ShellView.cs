using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Layout;
using Avalonia.Media;
using Microsoft.Extensions.DependencyInjection;
using VocabularyTrainer.Presentation;
using VocabularyTrainer.Presentation.Resources;
using VocabularyTrainer.Ui.Styling;
using VocabularyTrainer.Ui.Training;

namespace VocabularyTrainer.Ui.Views;

/// <summary>The open page and a bar of glass over its top, the same on every table, as macOS would have it.</summary>
internal sealed class ShellView : UserControl
{
	/// <summary>The height the pages leave free at the top for the bar.</summary>
	public const double BarSpace = 60;

	private readonly IServiceProvider _services;
	private readonly ShellViewModel _shell;
	private readonly Animator _animator;
	private Panel _pages = new();
	private readonly Dictionary<AppPage, OpenPage> _built = [];
	private readonly Dictionary<AppPage, Button> _tabs = [];
	private Border? _shade;
	private int _entering;

	public ShellView(IServiceProvider services, Animator animator)
	{
		_services = services;
		_shell = services.GetRequiredService<ShellViewModel>();
		_animator = animator;
		Build();
	}

	public CasinoTable Table => (CasinoTable)_built[AppPage.Training].View;

	protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
	{
		base.OnAttachedToVisualTree(e);
		_shell.PropertyChanged += OnShellChanged;
		_shell.LookChanged += Rebuild;
		_shell.CardsChanged += ChangeCards;
		_ = OpenAsync(_shell.Page);
	}

	protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
	{
		_shell.PropertyChanged -= OnShellChanged;
		_shell.LookChanged -= Rebuild;
		_shell.CardsChanged -= ChangeCards;
		base.OnDetachedFromVisualTree(e);
	}

	private void OnShellChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
	{
		foreach (var page in Pages.All.Where(page => page.Fresh && page.Page != _shell.Page))
			Drop(page.Page);
		_ = OpenAsync(_shell.Page);
	}

	private void Drop(AppPage page)
	{
		if (_built.Remove(page, out var built))
			_pages.Children.Remove(built.View);
	}

	private void Rebuild()
	{
		Look.Apply(Application.Current!, _shell.Settings.Theme);
		Build();
		_ = OpenAsync(_shell.Page);
	}

	// The pages with cards are out of sight while faces and backs are being chosen. The table is built again at once.
	private void ChangeCards()
	{
		foreach (var page in Pages.All.Where(page => page.ShowsCards && (page.Page == AppPage.Training || page.Page != _shell.Page)))
			Drop(page.Page);
		Page(AppPage.Training);
		// Whatever page is open stays so, the table included.
		_ = OpenAsync(_shell.Page);
	}

	private void Build()
	{
		_built.Clear();
		_tabs.Clear();
		// The old host still belongs to the layout being replaced.
		_pages = new Panel();

		// Behind the pages lies the cloth of the table, dimmed so that text on panels stays calm.
		var cloth = new TableBackdrop();
		_shade = new Border { Background = new SolidColorBrush(Color.Parse(Look.Current.IsLight ? "#30fff4dc" : "#66000000")), IsHitTestVisible = false };
		var layout = new Panel { ClipToBounds = true, Children = { cloth, _shade, _pages, Bar() } };

		// The table exists from the start: other pages tell it when words change.
		Page(AppPage.Training);
		Content = layout;
	}

	private Border Bar()
	{
		var divider = new Border { Width = 1, Height = 18, Margin = new Thickness(4, 0), Background = Glass("#30000000", "#30ffffff", "#20ffffff") };
		var tabs = Widgets.Row(2, [.. Pages.All.Where(page => page.Offered?.Invoke(_services) != false).SelectMany(page => page.SetApart ? new Control[] { divider, Tab(page) } : [Tab(page)])]);
		divider.VerticalAlignment = VerticalAlignment.Center;
		return new Border
		{
			Child = tabs,
			Padding = new Thickness(4),
			Margin = new Thickness(0, 10, 0, 0),
			Background = Glass("#d8f6f6f8", "#cc28282c", "#e6121212"),
			BorderBrush = Glass("#24000000", "#38ffffff", "#1cffffff"),
			BorderThickness = new Thickness(1),
			CornerRadius = new CornerRadius(13),
			BoxShadow = BoxShadows.Parse("0 6 20 0 #60000000"),
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Top,
		};
	}

	// Light glass on the light table, dark on the others and nearly black at night; no theme colours it.
	private static IBrush Glass(string light, string dark, string night) =>
		Look.Brush(Color.Parse(Look.Current.IsLight ? light : Art.Night ? night : dark));

	private Button Tab(PageDescriptor page)
	{
		var title = page.Title();
		var colour = Color.Parse(Look.Current.IsLight ? "#1d1d1f" : Art.Night ? "#9a9a9a" : "#f5f5f7");
		var glyph = new Avalonia.Controls.Shapes.Path
		{
			Data = Geometry.Parse(page.Icon),
			Stroke = Look.Brush(colour),
			StrokeThickness = 1.4,
			StrokeLineCap = PenLineCap.Round,
			StrokeJoin = PenLineJoin.Round,
			Stretch = Stretch.Uniform,
			Width = 16,
			Height = 16,
			VerticalAlignment = VerticalAlignment.Center,
		};
		var label = Widgets.Text(title, 13, colour);
		label.VerticalAlignment = VerticalAlignment.Center;
		var button = Widgets.Button(Widgets.Row(7, glyph, label), () => _shell.GoTo(page.Page), ButtonKind.Quiet, title);
		button.MinHeight = 32;
		button.Padding = new Thickness(11, 4);
		button.CornerRadius = new CornerRadius(9);
		ToolTip.SetTip(button, title);
		_tabs[page.Page] = button;
		return button;
	}

	private OpenPage Page(AppPage page)
	{
		if (_built.TryGetValue(page, out var built))
			return built;

		var descriptor = Pages.Of(page);
		built = descriptor.Build(_services, _animator);
		var control = built.View;
		if (!descriptor.FillsUnderBar)
			control.Margin = new Thickness(0, BarSpace, 0, 0);
		control.IsVisible = false;
		control.Opacity = 0;
		control.Transitions = [new DoubleTransition { Property = OpacityProperty, Duration = TimeSpan.FromMilliseconds(220), Easing = new CubicEaseOut() }];
		_built[page] = built;
		_pages.Children.Add(control);
		return built;
	}

	private async Task OpenAsync(AppPage page)
	{
		if (_shade is not null) _shade.IsVisible = page is not (AppPage.Training or AppPage.Decks);
		_services.GetService<PronunciationPlayer>()?.Stop();
		var opening = ++_entering;
		var shown = Page(page);
		foreach (var control in _built.Values.Select(built => built.View))
			if (control != shown.View)
			{
				control.IsVisible = false;
				control.Opacity = 0;
			}

		shown.View.IsVisible = true;
		shown.View.Opacity = 1;
		foreach (var (key, button) in _tabs)
			button.Background = key == page ? Glass("#1c000000", "#30ffffff", "#1effffff") : Brushes.Transparent;

		var runner = _services.GetRequiredService<ActionRunner>();
		// A movement or a request may still be running; the page loads right after it.
		while (runner.IsBusy && opening == _entering)
			await Task.Delay(30);
		if (opening == _entering && shown.Enter is { } enter)
			await enter();
	}
}
