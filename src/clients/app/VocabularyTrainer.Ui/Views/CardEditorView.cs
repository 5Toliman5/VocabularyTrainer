using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Common;
using VocabularyTrainer.Presentation;
using VocabularyTrainer.Presentation.Resources;
using VocabularyTrainer.Presentation.Settings;
using VocabularyTrainer.Ui.Styling;
using VocabularyTrainer.Ui.Training;

namespace VocabularyTrainer.Ui.Views;

/// <summary>The card being written on: its face, its fields and the ink they take from it.</summary>
internal sealed class CardEditorView
{
	private readonly DecksViewModel _model;
	private readonly Panel _cardArt = new() { IsHitTestVisible = false };
	private readonly Control _writing;
	private readonly TextBlock _wordLabel;
	private readonly TextBlock _translationLabel;
	private readonly TextBlock _wordError = Note();
	private readonly TextBlock _rowsError = Note();
	private readonly TextBlock _added = Note();
	private readonly TextBlock _cardPosition = new() { FontSize = 16, FontWeight = FontWeight.SemiBold, HorizontalAlignment = HorizontalAlignment.Right };
	private readonly CardSuggestionsView _suggestions;
	private readonly TextBox _word;
	private readonly EntryRows _rows;
	private readonly ScrollViewer _cardScroll;
	private readonly Button _addRow;
	private readonly Button _add;
	private readonly Button _pin;
	private IBrush _cardWordInk = Art.Ink;
	private IBrush _cardLabelInk = Art.Ink;
	private bool _darkCard;
	private Point? _dragStart;

	public CardEditorView(DecksViewModel model, string face, Func<int, Task> turn, Func<Task> add)
	{
		_model = model;
		_suggestions = new CardSuggestionsView(model);

		_word = Widgets.Input(model.Cards.NewWord, nameof(WordDraft.Value), Strings.WordHint, ValidationLimits.WordLength);
		_word.FontSize = 22;
		_word.MinHeight = 48;
		ToolTip.SetTip(_word, Strings.InputWordHint);

		_addRow = Ghost(Strings.AddEntry, () => { });
		_rows = new EntryRows(model.Cards.NewWord, newCard: true, add: _addRow);
		_rows.EntryFocused += entry => model.Suggestions.ActiveEntry = entry;
		_pin = Ghost(Strings.Pin, () => model.Cards.PinEntries = !model.Cards.PinEntries);
		ToolTip.SetTip(_pin, Strings.PinRowsHint);
		_add = Widgets.Button(Strings.AddCard, () => _ = add(), ButtonKind.Primary);
		_add.MinWidth = 150;
		ToolTip.SetTip(_add, Strings.AddDataHint);

		var (ink, _, label, _) = Art.WritingOf(face);
		_wordLabel = Label(Strings.WordLabel, label);
		_translationLabel = Label(Strings.Translations, label);
		var word = Widgets.Column(6, _wordLabel, _word, _wordError);
		Avalonia.Automation.AutomationProperties.SetName(_word, Strings.WordLabel);
		var form = Widgets.Column(10, _cardPosition, word, Widgets.Column(8, _translationLabel, _rows, _rowsError), _suggestions.Card);
		var actions = Widgets.Columns("Auto,Auto,*,Auto", 10, _addRow, _pin, new Panel(), _add);
		_cardScroll = new ScrollViewer { Content = form, Padding = new Thickness(0, 0, 8, 0) };
		var writing = Widgets.Rows("*,Auto", _cardScroll, Widgets.Column(8, _added, actions));
		writing.RowSpacing = 12;
		writing.Margin = new Thickness(60, 55, 60, 55);
		Dress(writing, ((ISolidColorBrush)ink).Color);
		_writing = writing;
		Card = new Grid { Background = Brushes.Transparent, Children = { _cardArt, writing }, VerticalAlignment = VerticalAlignment.Top };
		Card.Name = "DeckEditorCard";
		ToolTip.SetTip(Card, Strings.CardSwipeHint);
		Card.AddHandler(InputElement.PointerPressedEvent, (_, e) =>
		{
			var point = e.GetPosition(Card);
			if (e.GetCurrentPoint(Card).Properties.IsLeftButtonPressed && (point.X < 45 || point.X > Card.Bounds.Width - 45))
			{
				_dragStart = point;
				e.Pointer.Capture(Card);
			}
		}, Avalonia.Interactivity.RoutingStrategies.Tunnel);
		Card.AddHandler(InputElement.PointerReleasedEvent, (_, e) =>
		{
			if (_dragStart is not { } start) return;
			_dragStart = null;
			e.Pointer.Capture(null);
			var distance = e.GetPosition(Card).X - start.X;
			if (Math.Abs(distance) > 40) _ = turn(distance < 0 ? 1 : -1);
		}, Avalonia.Interactivity.RoutingStrategies.Tunnel);

		// Enter adds the card from any field.
		Card.AddHandler(InputElement.KeyDownEvent, (_, e) =>
		{
			if (e.KeyModifiers.HasFlag(KeyModifiers.Alt) && e.Key is Key.Left or Key.Right)
			{
				e.Handled = true;
				_ = turn(e.Key == Key.Right ? 1 : -1);
				return;
			}
			if (e.Key == Key.Enter && (e.KeyModifiers.HasFlag(KeyModifiers.Control) || e.Source is TextBox))
			{
				e.Handled = true;
				_ = add();
			}
		}, Avalonia.Interactivity.RoutingStrategies.Tunnel);
	}

	public Grid Card { get; }

	public void FocusWord() => _word.Focus();

	public void ScrollToTop() => _cardScroll.Offset = default;

	public void Refresh()
	{
		var cards = _model.Cards;
		_cardPosition.Text = cards.CardPosition;
		_cardPosition.IsVisible = cards.IsViewingCard;
		var actionName = cards.IsViewingCard ? Strings.Save : Strings.AddCard;
		((TextBlock)_add.Content!).Text = actionName;
		Avalonia.Automation.AutomationProperties.SetName(_add, actionName);

		var wordMissing = string.IsNullOrWhiteSpace(cards.NewWord.Value);
		Show(_wordError, wordMissing ? cards.AddError : "", Look.Current.Danger);
		Show(_rowsError, wordMissing ? "" : cards.AddError, Look.Current.Danger);
		Show(_added, cards.AddedNote, null);
		((TextBlock)_pin.Content!).Text = cards.PinEntries ? $"✓ {Strings.Pinned}" : Strings.Pin;
		_pin.IsVisible = !cards.IsViewingCard && cards.NewWord.Entries.Count > 1;
		_add.IsEnabled = _model.Selected is not null && !_model.Runner.IsBusy;
	}

	/// <summary>Margins of the writing for a card of this height; typed sheets keep their heading clear.</summary>
	public void Fit(double height)
	{
		var sheets = _model.Selected is { } selected && _model.BackOf(selected.Id) == CardBack.Sheets;
		_writing.Margin = height < 450
			? new Thickness(52, sheets ? 70 : 32, 52, 32)
			: new Thickness(60, sheets ? 105 : 55, 60, 55);
	}

	public void ShowFace()
	{
		var back = _model.Selected is { } selected ? _model.BackOf(selected.Id) : CardBack.Classic;
		var face = back == CardBack.Sheets ? Art.Toned("card-face-typewriter") : Art.FaceOnTable(_model.FaceOf(_model.Selected?.Id));
		var writing = back switch
		{
			CardBack.Paper => Art.PaperWriting,
			CardBack.Sheets => Art.SheetWriting,
			_ => Art.WritingOf(face),
		};
		(_cardWordInk, _, _cardLabelInk, _) = writing;
		_writing.Margin = back == CardBack.Sheets ? new Thickness(60, 105, 60, 55) : new Thickness(60, 55, 60, 55);
		_darkCard = back is not (CardBack.Paper or CardBack.Sheets) && face.Replace("-evening", "") is "card-face-blueprint" or "card-face-royal" or "card-face-onyx" or "card-face-night";
		_wordLabel.Foreground = _translationLabel.Foreground = _cardPosition.Foreground = _cardLabelInk;
		_suggestions.SetInk(_cardWordInk);
		var ink = ((ISolidColorBrush)_cardWordInk).Color;
		Dress(_writing, ink);
		foreach (var button in new[] { _addRow, _pin })
		{
			((TextBlock)button.Content!).Foreground = _cardWordInk;
			button.Background = Faint(ink, 0x14);
			button.BorderBrush = Faint(ink, 0x80);
		}

		_cardArt.Children.Clear();
		if (back == CardBack.Paper)
		{
			var scrap = new PaperScrap { Width = CardControl.CardWidth, Height = CardControl.CardHeight, Texture = "paper-sheet" };
			scrap.Cut(PaperScrap.Outline(1, mirrored: true));
			_cardArt.Children.Add(new Viewbox { Child = scrap, Stretch = Stretch.Fill });
		}
		else
		{
			_cardArt.Children.Add(new PaperCard { Face = face });
		}
	}

	private static TextBlock Note()
	{
		var note = Widgets.Text("", 14, wrap: true);
		note.IsVisible = false;
		return note;
	}

	// Without a colour the note is written in the ink of the card.
	private void Show(TextBlock note, string text, Color? colour)
	{
		note.Text = text;
		note.IsVisible = text.Length > 0;
		var brush = colour is null ? _cardLabelInk : _darkCard
			? Look.Brush(Color.Parse("#ffb4a0"))
			: Look.Brush(Color.Parse("#a11f12"));
		note.Foreground = brush;
	}

	private static TextBlock Label(string value, IBrush ink)
	{
		var label = Widgets.Text(value.ToUpper(System.Globalization.CultureInfo.CurrentCulture), 12);
		label.Foreground = ink;
		label.LetterSpacing = 2;
		return label;
	}

	/// <summary>A button drawn in the card's ink.</summary>
	private static Button Ghost(string text, Action click)
	{
		var button = Widgets.Button(text, click);
		var (ink, _, _, _) = Art.Writing;
		var colour = ((ISolidColorBrush)ink).Color;
		((TextBlock)button.Content!).Foreground = ink;
		button.Background = Faint(colour, 0x14);
		button.BorderBrush = Faint(colour, 0x60);
		button.Padding = new Thickness(14, 8);
		return button;
	}

	private static SolidColorBrush Faint(Color colour, byte alpha) => new(new Color(alpha, colour.R, colour.G, colour.B));

	// The fields on the card take its ink instead of the colours of the theme.
	private static void Dress(Control surface, Color ink)
	{
		void Set(IBrush brush, params string[] keys)
		{
			foreach (var key in keys)
				surface.Resources[key] = brush;
		}

		var solid = Look.Brush(ink);
		Set(Faint(ink, 0x12), "TextControlBackground", "ComboBoxBackground");
		Set(Faint(ink, 0x1c), "TextControlBackgroundPointerOver", "TextControlBackgroundFocused",
			"ComboBoxBackgroundPointerOver", "ComboBoxBackgroundPressed");
		Set(solid, "TextControlForeground", "TextControlForegroundPointerOver", "TextControlForegroundFocused",
			"ComboBoxForeground", "ComboBoxForegroundFocused", "ComboBoxForegroundFocusedPressed", "ComboBoxDropDownGlyphForeground",
			"ButtonForeground", "ButtonForegroundPointerOver", "ButtonForegroundPressed", "ButtonForegroundDisabled");
		Set(solid, "TextControlPlaceholderForeground", "TextControlPlaceholderForegroundPointerOver", "TextControlPlaceholderForegroundFocused");
		Set(Faint(ink, 0x88), "TextControlBorderBrush", "ComboBoxBorderBrush");
		Set(Faint(ink, 0xb0), "TextControlBorderBrushPointerOver", "TextControlBorderBrushFocused", "ComboBoxBorderBrushPointerOver");
		Avalonia.Controls.Documents.TextElement.SetForeground(surface, solid);
	}
}
