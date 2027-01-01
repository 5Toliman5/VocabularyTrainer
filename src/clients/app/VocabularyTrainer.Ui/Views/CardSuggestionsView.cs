using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using VocabularyTrainer.Presentation;
using VocabularyTrainer.Presentation.Resources;

namespace VocabularyTrainer.Ui.Views;

internal sealed class CardSuggestionsView
{
	private readonly DecksViewModel _model;
	private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(650) };
	private readonly WrapPanel _results = new() { Orientation = Orientation.Horizontal };
	private readonly TextBlock _title = new() { Text = Strings.SuggestionTitle, FontSize = 13 };
	private readonly TextBlock _status = new() { FontSize = 12, TextWrapping = TextWrapping.Wrap };
	private readonly RadioButton _separate = new() { Content = Strings.SuggestionSeparate, GroupName = "SuggestionPlacement", IsChecked = true };
	private readonly RadioButton _comma = new() { Content = Strings.SuggestionComma, GroupName = "SuggestionPlacement" };
	private IBrush? _ink;

	public Control Card { get; }

	public CardSuggestionsView(DecksViewModel model)
	{
		_model = model;
		_separate.IsCheckedChanged += (_, _) => { if (_separate.IsChecked == true) _model.Suggestions.Comma = false; };
		_comma.IsCheckedChanged += (_, _) => { if (_comma.IsChecked == true) _model.Suggestions.Comma = true; };
		var modes = Widgets.Row(8, _separate, _comma);
		Card = Widgets.Column(4, _title, modes, _status, _results);
		Card.IsVisible = model.Suggestions.Available;
		Card.AttachedToVisualTree += (_, _) => Attach();
		Card.DetachedFromVisualTree += (_, _) => Detach();
		_timer.Tick += async (_, _) =>
		{
			_timer.Stop();
			if (Card.IsEffectivelyVisible && !string.IsNullOrWhiteSpace(_model.Cards.NewWord.Value))
				await _model.Runner.ReportAsync(_model.Suggestions.FindAsync);
		};
	}

	public void SetInk(IBrush ink)
	{
		_ink = ink;
		_title.Foreground = _status.Foreground = _separate.Foreground = _comma.Foreground = ink;
		foreach (var button in _results.Children.OfType<Button>()) Dress(button);
	}

	private void Dress(Button button)
	{
		if (_ink is not ISolidColorBrush solid) return;
		var colour = solid.Color;
		button.Foreground = _ink;
		if (button.Content is TextBlock text) text.Foreground = _ink;
		button.Background = new SolidColorBrush(Color.FromArgb(28, colour.R, colour.G, colour.B));
		button.BorderBrush = new SolidColorBrush(Color.FromArgb(130, colour.R, colour.G, colour.B));
		button.BorderThickness = new Thickness(1);
		button.Padding = new Thickness(12, 6);
	}

	private void Attach()
	{
		_model.PropertyChanged += DeckChanged;
		_model.Suggestions.PropertyChanged += SuggestionsChanged;
		_model.Cards.NewWord.PropertyChanged += WordChanged;
		Render();
		Schedule();
	}

	private void Detach()
	{
		_timer.Stop();
		_model.PropertyChanged -= DeckChanged;
		_model.Suggestions.PropertyChanged -= SuggestionsChanged;
		_model.Cards.NewWord.PropertyChanged -= WordChanged;
	}

	private void WordChanged(object? sender, PropertyChangedEventArgs e)
	{
		if (e.PropertyName == nameof(WordDraft.Value)) Schedule();
	}

	private void DeckChanged(object? sender, PropertyChangedEventArgs e)
	{
		if (e.PropertyName == nameof(DecksViewModel.Selected)) Schedule();
	}

	private void SuggestionsChanged(object? sender, PropertyChangedEventArgs e) => Render();

	private void Schedule()
	{
		_timer.Stop();
		if (_model.Suggestions.Available && !string.IsNullOrWhiteSpace(_model.Cards.NewWord.Value)) _timer.Start();
	}

	private void Render()
	{
		_status.Text = _model.Suggestions.Message;
		_status.IsVisible = _status.Text.Length > 0 && _status.Text != Strings.SuggestionSelect;
		_results.Children.Clear();
		foreach (var option in _model.Suggestions.Options)
		{
			var name = option.IsApproximate ? $"{option.Text} ({Strings.SuggestionApproximate})" : option.Text;
			var description = option.Meaning is { Length: > 0 } ? $"{name} — {option.Meaning}" : name;
			var select = Widgets.Button(name, () => _model.Suggestions.Use(option));
			select.Margin = new Thickness(0, 0, 6, 6);
			Dress(select);
			ToolTip.SetTip(select, description);
			_results.Children.Add(select);
		}
	}
}
