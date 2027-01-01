using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using VocabularyTrainer.Presentation;
using VocabularyTrainer.Presentation.Resources;
using VocabularyTrainer.Ui.Styling;
using VocabularyTrainer.Ui.Training;

namespace VocabularyTrainer.Ui.Views;

internal sealed class DeckSelectionView
{
	private readonly DecksViewModel _model;
	private readonly StackPanel _decks = new() { Spacing = 10 };

	public DeckSelectionView(DecksViewModel model)
	{
		_model = model;
		var newDeck = Widgets.Button($"+ {Strings.NewDeck}", model.NewDeck);
		ToolTip.SetTip(newDeck, Strings.NewDeckHint);
		var list = new ScrollViewer { Content = _decks, Padding = new Thickness(0, 2, 10, 2) };
		ToolTip.SetTip(list, Strings.DeckListHint);
		var rows = Widgets.Rows("*,Auto", list, newDeck);
		rows.RowSpacing = 12;
		Content = Widgets.Panel(rows, 12);
		Content.Name = "DeckSelectionPanel";
	}

	public Control Content { get; }

	public void Refresh()
	{
		_decks.Children.Clear();
		foreach (var deck in _model.Decks)
		{
			var stack = DeckArt.Stack(DeckTiles.ColourOf(deck.ColorRgb), deck.WordCount, deck.Name, _model.BackOf(deck.Id));
			stack.MaxWidth = 250;
			var note = Widgets.Muted(DeckTiles.Cards(deck.WordCount), 12);
			note.HorizontalAlignment = HorizontalAlignment.Center;
			var button = Widgets.Button(Widgets.Column(2, stack, note), () => _model.Select(deck.Id), ButtonKind.Quiet,
				$"{deck.Name}, {DeckTiles.Cards(deck.WordCount)}");
			Widgets.KeepPicturesSharp(button);
			button.HorizontalAlignment = HorizontalAlignment.Stretch;
			button.HorizontalContentAlignment = HorizontalAlignment.Stretch;
			button.Padding = new Thickness(6);
			button.BorderThickness = new Thickness(2);
			ToolTip.SetTip(button, $"{deck.Name}\n{Strings.DeckListHint}");
			button.AddHandler(InputElement.PointerPressedEvent, async (_, e) =>
			{
				if (!e.GetCurrentPoint(button).Properties.IsRightButtonPressed) return;

				e.Handled = true;
				if (await _model.SelectAsync(deck.Id)) await _model.EditDeckForCardsAsync();
			}, Avalonia.Interactivity.RoutingStrategies.Tunnel);
			if (_model.Selected?.Id == deck.Id)
			{
				button.BorderBrush = Look.Brush(Look.Current.Accent);
				button.Background = Look.Brush(Color.Parse("#30000000"));
			}

			_decks.Children.Add(button);
		}
	}
}
