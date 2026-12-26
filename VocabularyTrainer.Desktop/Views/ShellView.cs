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

/// <summary>The leather shelf on the left and the open page beside it.</summary>
internal sealed class ShellView : UserControl
{
	public const double RailWidth = 96;

	private readonly IServiceProvider _services;
	private readonly ShellViewModel _shell;
	private readonly Animator _animator;
	private Panel _pages = new();
	private readonly Dictionary<AppPage, Control> _built = [];
	private readonly Dictionary<AppPage, Button> _rail = [];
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
		_rail.Clear();
		// The old host still belongs to the layout being replaced.
		_pages = new Panel();

		var top = Ui.Column(8,
			RailButton(AppPage.Training, Strings.TrainingPage, "M3 7 L13 4 L18 20 L8 23 Z M14 4 L21 5 L20 19"),
			RailButton(AppPage.Decks, Strings.DecksPage, "M4 8 H20 V22 H4 Z M6 5 H18 M8 2 H16 M9 15 H15 M12 12 V18"),
			RailButton(AppPage.Words, Strings.MyWordsTitle, "M12 5 C9 3 5 3 3 4 V20 C5 19 9 19 12 21 C15 19 19 19 21 20 V4 C19 3 15 3 12 5 V21"),
			RailButton(AppPage.Appearance, Strings.Appearance, "M12 3 C6 3 2 7 2 12 C2 17 6 21 11 21 C14 21 12 17 15 16 C18 15 22 17 22 12 C22 7 18 3 12 3 Z M7 9 H7.5 M12 7 H12.5 M17 9 H17.5 M7 14 H7.5"));
		var bottom = RailButton(AppPage.Account, Strings.Account, "M12 3 C9 3 7 5 7 8 C7 11 9 13 12 13 C15 13 17 11 17 8 C17 5 15 3 12 3 Z M4 22 C4 17 8 15 12 15 C16 15 20 17 20 22");
		top.VerticalAlignment = VerticalAlignment.Top;
		bottom.VerticalAlignment = VerticalAlignment.Bottom;

		var leather = Art.Picture(Art.Toned("rail"), RailWidth, double.NaN);
		leather.Stretch = Stretch.UniformToFill;
		var rail = new Panel
		{
			Width = RailWidth,
			ClipToBounds = true,
			Children = { leather, new Border { Padding = new Thickness(8, 16), Child = new Panel { Children = { top, bottom } } } },
		};
		var edge = new Border { BoxShadow = BoxShadows.Parse("6 0 18 0 #90000000"), Child = rail, ZIndex = 1 };

		// Behind the pages lies the cloth of the table, dimmed so that text on panels stays calm.
		var cloth = Art.Picture(Look.Current.Table, double.NaN, double.NaN);
		cloth.Stretch = Stretch.UniformToFill;
		var shade = new Border { Background = new SolidColorBrush(Color.Parse(Look.Current.IsLight ? "#30fff4dc" : "#66000000")) };
		var content = new Panel { ClipToBounds = true, Children = { cloth, shade, _pages } };

		var layout = new Grid { ColumnDefinitions = ColumnDefinitions.Parse("Auto,*") };
		Grid.SetColumn(content, 1);
		layout.Children.AddRange([edge, content]);

		// The table exists from the start: other pages tell it when words change.
		Page(AppPage.Training);
		Content = layout;
	}

	private Button RailButton(AppPage page, string title, string icon)
	{
		var colour = Look.Brush(Color.Parse(Art.Night ? "#a0a0a0" : "#f0d99a"));
		var glyph = new Avalonia.Controls.Shapes.Path
		{
			Data = Geometry.Parse(icon),
			Stroke = colour,
			StrokeThickness = 1.7,
			StrokeLineCap = PenLineCap.Round,
			StrokeJoin = PenLineJoin.Round,
			Width = 24,
			Height = 25,
			HorizontalAlignment = HorizontalAlignment.Center,
		};
		var label = Ui.Text(title, 11, Color.Parse(Art.Night ? "#9a9a9a" : "#f4e7c4"), wrap: true);
		label.TextAlignment = TextAlignment.Center;
		var button = Ui.Button(Ui.Column(5, glyph, label), () => _shell.GoTo(page), ButtonKind.Quiet, title);
		button.Width = RailWidth - 16;
		button.Padding = new Thickness(2, 10);
		ToolTip.SetTip(button, title);
		_rail[page] = button;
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
			AppPage.Appearance => new AppearanceView(_shell, _services.GetRequiredService<TrainingViewModel>().PaperDecks),
			_ => new AccountView(_services.GetRequiredService<AccountViewModel>(), _shell),
		};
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
		foreach (var (key, button) in _rail)
		{
			button.Background = Look.Brush(key == page ? Color.Parse("#50000000") : Colors.Transparent);
			button.BorderBrush = Look.Brush(key == page ? Color.Parse(Art.Night ? "#6a6a6a" : "#e8c875") : Colors.Transparent);
		}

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
