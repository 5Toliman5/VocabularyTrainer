using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Layout;
using Avalonia.Media;
using Microsoft.Extensions.DependencyInjection;
using VocabularyTrainer.Desktop.Presentation;
using VocabularyTrainer.Desktop.Resources;
using VocabularyTrainer.Desktop.Styling;
using VocabularyTrainer.Desktop.Training;

namespace VocabularyTrainer.Desktop.Views;

/// <summary>The open page and a bar of glass over its top, the same on every table, as macOS would have it.</summary>
internal sealed class ShellView : UserControl
{
	/// <summary>The height the pages leave free at the top for the bar.</summary>
	public const double BarSpace = 60;

	private readonly IServiceProvider _services;
	private readonly ShellViewModel _shell;
	private readonly Animator _animator;
	private Panel _pages = new();
	private readonly Dictionary<AppPage, Control> _built = [];
	private readonly Dictionary<AppPage, Button> _tabs = [];
	private int _entering;

	public ShellView(IServiceProvider services, Animator animator)
	{
		_services = services;
		_shell = services.GetRequiredService<ShellViewModel>();
		_animator = animator;
		Build();
	}

	public CasinoTable Table => (CasinoTable)_built[AppPage.Training];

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
		// What may be chosen there depends on the decks, which change on other screens.
		if (_shell.Page != AppPage.Appearance && _built.Remove(AppPage.Appearance, out var appearance))
			_pages.Children.Remove(appearance);
		_ = OpenAsync(_shell.Page);
	}

	private void Rebuild()
	{
		Look.Apply(Application.Current!, _shell.Settings.Theme);
		Build();
		_ = OpenAsync(_shell.Page);
	}

	// The table and the editor of a new card show cards; both are out of sight while they are being chosen.
	private void ChangeCards()
	{
		if (_built.Remove(AppPage.Training, out var table))
			_pages.Children.Remove(table);
		if (_shell.Page != AppPage.Decks && _built.Remove(AppPage.Decks, out var decks))
			_pages.Children.Remove(decks);
		Page(AppPage.Training);
		// Whatever page is open stays so, the table included.
		_ = OpenAsync(_shell.Page);
	}

	private void Build()	{
		_built.Clear();
		_tabs.Clear();
		// The old host still belongs to the layout being replaced.
		_pages = new Panel();

		// Behind the pages lies the cloth of the table, dimmed so that text on panels stays calm.
		var cloth = Art.Picture(Look.Current.Table, double.NaN, double.NaN);
		cloth.Stretch = Stretch.UniformToFill;
		var shade = new Border { Background = new SolidColorBrush(Color.Parse(Look.Current.IsLight ? "#30fff4dc" : "#66000000")) };
		var layout = new Panel { ClipToBounds = true, Children = { cloth, shade, _pages, Bar() } };

		// The table exists from the start: other pages tell it when words change.
		Page(AppPage.Training);
		Content = layout;
	}

	private Border Bar()
	{
		var divider = new Border { Width = 1, Height = 18, Margin = new Thickness(4, 0), Background = Glass("#30000000", "#30ffffff", "#20ffffff") };
		var tabs = Ui.Row(2,
			Tab(AppPage.Training, Strings.TrainingPage, "M3 7 L13 4 L18 20 L8 23 Z M14 4 L21 5 L20 19"),
			Tab(AppPage.Decks, Strings.DecksPage, "M4 8 H20 V22 H4 Z M6 5 H18 M8 2 H16 M9 15 H15 M12 12 V18"),
			Tab(AppPage.Words, Strings.MyWordsTitle, "M12 5 C9 3 5 3 3 4 V20 C5 19 9 19 12 21 C15 19 19 19 21 20 V4 C19 3 15 3 12 5 V21"),
			Tab(AppPage.Appearance, Strings.Appearance, "M12 3 C6 3 2 7 2 12 C2 17 6 21 11 21 C14 21 12 17 15 16 C18 15 22 17 22 12 C22 7 18 3 12 3 Z M7 9 H7.5 M12 7 H12.5 M17 9 H17.5 M7 14 H7.5"),
			divider,
			Tab(AppPage.Account, Strings.Account, "M12 3 C9 3 7 5 7 8 C7 11 9 13 12 13 C15 13 17 11 17 8 C17 5 15 3 12 3 Z M4 22 C4 17 8 15 12 15 C16 15 20 17 20 22"));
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

	private Button Tab(AppPage page, string title, string icon)
	{
		var colour = Color.Parse(Look.Current.IsLight ? "#1d1d1f" : Art.Night ? "#9a9a9a" : "#f5f5f7");
		var glyph = new Avalonia.Controls.Shapes.Path
		{
			Data = Geometry.Parse(icon),
			Stroke = Look.Brush(colour),
			StrokeThickness = 1.4,
			StrokeLineCap = PenLineCap.Round,
			StrokeJoin = PenLineJoin.Round,
			Stretch = Stretch.Uniform,
			Width = 16,
			Height = 16,
			VerticalAlignment = VerticalAlignment.Center,
		};
		var label = Ui.Text(title, 13, colour);
		label.VerticalAlignment = VerticalAlignment.Center;
		var button = Ui.Button(Ui.Row(7, glyph, label), () => _shell.GoTo(page), ButtonKind.Quiet, title);
		button.MinHeight = 32;
		button.Padding = new Thickness(11, 4);
		button.CornerRadius = new CornerRadius(9);
		ToolTip.SetTip(button, title);
		_tabs[page] = button;
		return button;
	}

	private Control Page(AppPage page)
	{
		if (_built.TryGetValue(page, out var built))
			return built;

		Control control = page switch
		{
			AppPage.Training => new CasinoTable(_services.GetRequiredService<TrainingViewModel>(), _animator),
			AppPage.Decks => new DecksView(_services.GetRequiredService<DecksViewModel>(), _animator),
			AppPage.Words => new WordsView(_services.GetRequiredService<WordsViewModel>()),
			AppPage.Appearance => new AppearanceView(_shell, _services.GetRequiredService<TrainingViewModel>()),
			_ => new AccountView(_services.GetRequiredService<AccountViewModel>(), _shell),
		};
		// The table makes its own room, so that its cloth still reaches the top of the window.
		if (control is not CasinoTable)
			control.Margin = new Thickness(0, BarSpace, 0, 0);
		control.IsVisible = false;
		control.Opacity = 0;
		control.Transitions = [new DoubleTransition { Property = OpacityProperty, Duration = TimeSpan.FromMilliseconds(220), Easing = new CubicEaseOut() }];
		_built[page] = control;
		_pages.Children.Add(control);
		return control;
	}

	private async Task OpenAsync(AppPage page)
	{
		var opening = ++_entering;
		var shown = Page(page);
		foreach (var control in _built.Values)
			if (control != shown)
			{
				control.IsVisible = false;
				control.Opacity = 0;
			}

		shown.IsVisible = true;
		shown.Opacity = 1;
		foreach (var (key, button) in _tabs)
			button.Background = key == page ? Glass("#1c000000", "#30ffffff", "#1effffff") : Brushes.Transparent;

		var runner = _services.GetRequiredService<ActionRunner>();
		// A movement or a request may still be running; the page loads right after it.
		while (runner.IsBusy && opening == _entering)
			await Task.Delay(30);
		if (opening != _entering)
			return;

		switch (page)
		{
			case AppPage.Training:
				Table.FocusTable();
				await _services.GetRequiredService<TrainingViewModel>().EnterAsync();
				break;
			case AppPage.Decks:
				await _services.GetRequiredService<DecksViewModel>().EnterAsync();
				break;
			case AppPage.Words:
				await _services.GetRequiredService<WordsViewModel>().EnterAsync();
				break;
			case AppPage.Account:
				await _services.GetRequiredService<AccountViewModel>().EnterAsync();
				break;
		}
	}
}
