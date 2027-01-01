using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Common;
using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.Presentation;
using VocabularyTrainer.Presentation.Resources;
using VocabularyTrainer.Presentation.Settings;
using VocabularyTrainer.Ui.Styling;
using VocabularyTrainer.Ui.Training;

namespace VocabularyTrainer.Ui.Views;

/// <summary>The card and deck on the table, with deck details and selection at the right.</summary>
internal sealed class DecksView : ScreenView
{
	// The standard card and how many lines it holds.
	private const double CardWidth = 620;

	private readonly DecksViewModel _model;
	private readonly Animator _animator;
	private readonly string _face;
	private readonly Panel _cardArt = new() { IsHitTestVisible = false };
	private readonly Control _writing;
	private readonly TextBlock _wordLabel;
	private readonly TextBlock _translationLabel;
	private readonly Button _addRow;
	private IBrush _cardWordInk = Art.Ink;
	private IBrush _cardLabelInk = Art.Ink;
	private bool _darkCard;
	private readonly StackPanel _decks = new() { Spacing = 10 };
	private readonly ContentControl _preview = new() { HorizontalContentAlignment = HorizontalAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
	private readonly TextBlock _title = Widgets.Heading("", 22);
	private readonly TextBlock _count = Widgets.Text("", 15);
	private readonly TextBlock _details = Widgets.Muted("", wrap: true);
	private readonly TextBlock _wordError = Note();
	private readonly TextBlock _rowsError = Note();
	private readonly TextBlock _added = Note();
	private readonly CardSuggestionsView _suggestions;
	private readonly TextBlock _cardPosition = new() { FontSize = 16, FontWeight = FontWeight.SemiBold, HorizontalAlignment = HorizontalAlignment.Right };
	private Point? _dragStart;
	private bool _turning;
	private readonly Button _newDeck;
	private readonly Button _settings;
	private readonly Button _add;
	private readonly Button _pin;
	private readonly TextBox _word;
	private readonly Grid _card;
	private readonly Panel _stage = new();
	private readonly EntryRows _rows;
	private readonly ScrollViewer _cardScroll;
	private readonly Control _deckList;
	private readonly Control _side;
	private readonly ContentControl _languages = new();
	private readonly Viewbox _navigation;
	private readonly ChipButton _previous;
	private readonly ChipButton _next;
	private readonly ChipButton _newCard;
	private readonly Panel _root = new();
	private readonly Panel _overlay = new();
	private DeckDraft? _shown;
	private DeckCardMotion? _flight;

	public DecksView(DecksViewModel model, Animator animator, CardFace face = CardFace.Medallions)
	{
		_model = model;
		_animator = animator;
		_face = Art.FaceOnTable(face);
		_suggestions = new CardSuggestionsView(model);
		Watch(model, model.Runner);

		_newDeck = Widgets.Button($"+ {Strings.NewDeck}", model.NewDeck);
		ToolTip.SetTip(_newDeck, Strings.NewDeckHint);
		var list = new ScrollViewer { Content = _decks, Padding = new Thickness(0, 2, 10, 2) };
		ToolTip.SetTip(list, Strings.DeckListHint);
		var listRows = Widgets.Rows("*,Auto", list, _newDeck);
		listRows.RowSpacing = 12;
		_deckList = Widgets.Panel(listRows, 12);
		_deckList.Name = "DeckSelectionPanel";

		_word = Widgets.Input(model.NewWord, nameof(WordDraft.Value), Strings.WordHint, ValidationLimits.WordLength);
		_word.FontSize = 22;
		_word.MinHeight = 48;
		ToolTip.SetTip(_word, Strings.InputWordHint);

		_addRow = Ghost(Strings.AddEntry, () => { });
		_rows = new EntryRows(model.NewWord, newCard: true, add: _addRow);
		_rows.EntryFocused += entry => model.ActiveEntry = entry;
		_pin = Ghost(Strings.Pin, () => model.PinEntries = !model.PinEntries);
		ToolTip.SetTip(_pin, Strings.PinRowsHint);
		_add = Widgets.Button(Strings.AddCard, () => _ = AddAsync(), ButtonKind.Primary);
		_add.MinWidth = 150;
		ToolTip.SetTip(_add, Strings.AddDataHint);

		var (ink, _, label, _) = Art.WritingOf(_face);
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
		_card = new Grid { Background = Brushes.Transparent, Children = { _cardArt, writing }, VerticalAlignment = VerticalAlignment.Top };
		_card.Name = "DeckEditorCard";
		ToolTip.SetTip(_card, Strings.CardSwipeHint);
		_card.AddHandler(PointerPressedEvent, (_, e) =>
		{
			var point = e.GetPosition(_card);
			if (e.GetCurrentPoint(_card).Properties.IsLeftButtonPressed && (point.X < 45 || point.X > _card.Bounds.Width - 45))
			{
				_dragStart = point;
				e.Pointer.Capture(_card);
			}
		}, Avalonia.Interactivity.RoutingStrategies.Tunnel);
		_card.AddHandler(PointerReleasedEvent, (_, e) =>
		{
			if (_dragStart is not { } start) return;
			_dragStart = null;
			e.Pointer.Capture(null);
			var distance = e.GetPosition(_card).X - start.X;
			if (Math.Abs(distance) > 40) _ = TurnCardAsync(distance < 0 ? 1 : -1);
		}, Avalonia.Interactivity.RoutingStrategies.Tunnel);
		var backPicture = $"{Look.Current.Buttons}-back";
		var nextPicture = backPicture;
		_previous = ChipButton.Create(backPicture, Strings.CardPrevious, "←", () => _ = TurnCardAsync(-1));
		_next = ChipButton.Create(nextPicture, Strings.CardNext, "→", () => _ = TurnCardAsync(1), mirror: true);
		ToolTip.SetTip(_previous, Strings.CardBrowsingHint);
		ToolTip.SetTip(_next, Strings.CardBrowsingHint);
		var newPicture = $"{Look.Current.Buttons}-new";
		_newCard = ChipButton.Create(newPicture, Strings.CardNew, "+", () => _ = ReturnToNewCardAsync());
		_newCard.IsVisible = false;
		var newSlot = ChipWithShadow(_newCard, newPicture);
		newSlot.Opacity = 0;
		_newCard.PropertyChanged += (_, e) => { if (e.Property == IsVisibleProperty) newSlot.Opacity = _newCard.IsVisible ? 1 : 0; };

		var navigation = new Canvas { Width = 1440, Height = 900 };
		void Place(Control control, double x)
		{
			var point = Projection.Screen(x, 780);
			Canvas.SetLeft(control, point.X - 75);
			Canvas.SetTop(control, point.Y - 70);
			navigation.Children.Add(control);
		}

		Place(ChipWithShadow(_previous, backPicture), 560);
		Place(ChipWithShadow(_next, nextPicture), 720);
		Place(newSlot, 880);

		_navigation = new Viewbox { Child = navigation, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
		_stage.Children.AddRange([_preview, _card, _navigation]);
		_stage.SizeChanged += (_, _) =>
		{
			SizeCard();
			Avalonia.Threading.Dispatcher.UIThread.Post(SizeCard, Avalonia.Threading.DispatcherPriority.Loaded);
		};
		_card.Margin = new Thickness(0, 0, 0, 12);

		// Enter adds the card from any field.
		_card.AddHandler(KeyDownEvent, (_, e) =>
		{
			if (e.KeyModifiers.HasFlag(KeyModifiers.Alt) && e.Key is Key.Left or Key.Right)
			{
				e.Handled = true;
				_ = TurnCardAsync(e.Key == Key.Right ? 1 : -1);
				return;
			}
			if (e.Key == Key.Enter && (e.KeyModifiers.HasFlag(KeyModifiers.Control) || e.Source is TextBox))
			{
				e.Handled = true;
				_ = AddAsync();
			}
		}, Avalonia.Interactivity.RoutingStrategies.Tunnel);

		_settings = Widgets.Button($"⚙  {Strings.DeckSettings}", () => _ = model.EditDeckForCardsAsync());
		WrapButton(_settings);
		ToolTip.SetTip(_preview, Strings.CardBrowse);
		_preview.Transitions = [new Avalonia.Animation.TransformOperationsTransition { Property = RenderTransformProperty, Duration = TimeSpan.FromMilliseconds(160) }];
		_preview.PointerEntered += (_, _) => _preview.RenderTransform = Avalonia.Media.Transformation.TransformOperations.Parse("translate(0px, -8px)");
		_preview.PointerExited += (_, _) => _preview.RenderTransform = Avalonia.Media.Transformation.TransformOperations.Parse("translate(0px, 0px)");
		_preview.AddHandler(PointerPressedEvent, (_, e) =>
		{
			if (_model.Selected is null) return;
			if (e.GetCurrentPoint(_preview).Properties.IsLeftButtonPressed)
			{
				e.Handled = true;
				_ = TurnCardAsync(1);
				return;
			}
			if (!e.GetCurrentPoint(_preview).Properties.IsRightButtonPressed) return;

			e.Handled = true;
			_ = _model.EditDeckForCardsAsync();
		}, Avalonia.Interactivity.RoutingStrategies.Tunnel);
		_title.TextWrapping = TextWrapping.Wrap;
		_title.TextAlignment = _count.TextAlignment = _details.TextAlignment = TextAlignment.Center;
		var chosen = Widgets.Column(10, _title, _count, _details, _settings, _languages);
		var right = Widgets.Panel(new ScrollViewer { Content = chosen }, 16);
		right.Name = "DeckDetailsPanel";
		_preview.Name = "DeckTableStack";
		right.VerticalAlignment = VerticalAlignment.Top;
		right.MaxHeight = 520;
		_side = Widgets.Columns("5*,7*", 10, right, _deckList);
		_side.HorizontalAlignment = HorizontalAlignment.Right;
		_side.VerticalAlignment = VerticalAlignment.Stretch;

		var header = Widgets.Column(2, Widgets.Heading(Strings.DecksPage), Widgets.Muted(Strings.DecksSubtitle, wrap: true));
		var plate = Art.Plate(header, new Thickness(18, 8));
		plate.HorizontalAlignment = HorizontalAlignment.Left;
		var table = new Panel { Children = { _stage } };
		var page = Widgets.Rows("Auto,*", plate, table);
		page.RowSpacing = 16;
		page.Margin = new Thickness(24, 20);
		_side.Margin = new Thickness(0, 0, 24, 0);
		_root.Children.AddRange([page, _side]);
		Content = new Panel { Children = { _root, _overlay } };

		model.DecksChanged += () => Render(nameof(DecksViewModel.Selected));
		model.CardSaved += Fly;
		// The size follows the lines; easing it only where things may move at all.
		if (!animator.Instant)
			_card.Transitions =
			[
				new Avalonia.Animation.DoubleTransition { Property = HeightProperty, Duration = TimeSpan.FromMilliseconds(220), Easing = new Avalonia.Animation.Easings.CubicEaseOut() },
			];
		SizeChanged += (_, _) => _flight?.Finish();
	}

	protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
	{
		base.OnAttachedToVisualTree(e);
		_model.NewWord.Entries.CollectionChanged += OnLinesChanged;
		SizeCard();
	}

	protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
	{
		_model.NewWord.Entries.CollectionChanged -= OnLinesChanged;
		base.OnDetachedFromVisualTree(e);
	}

	private void OnLinesChanged(object? sender, System.Collections.Specialized.NotifyCollectionChangedEventArgs e) => SizeCard();

	private static Control ChipWithShadow(ChipButton button, string picture)
	{
		var canvas = new Canvas { Width = 150, Height = 196 };
		var shadow = ChipButton.Shadow(picture);
		Canvas.SetLeft(shadow, -30);
		Canvas.SetTop(shadow, -30);
		canvas.Children.AddRange([shadow, button]);
		return canvas;
	}

	private static void WrapButton(Button button)
	{
		if (button.Content is not TextBlock text) return;
		text.TextWrapping = TextWrapping.Wrap;
		text.TextTrimming = TextTrimming.None;
		text.TextAlignment = TextAlignment.Center;
	}

	private Task TurnCardAsync(int direction) => AnimateCardAsync(() => _model.BrowseCardAsync(direction));
	private Task ReturnToNewCardAsync() => AnimateCardAsync(_model.ReturnToNewCardAsync);

	private async Task AnimateCardAsync(Func<Task> action)
	{
		if (_turning || _flight is not null) return;
		_turning = true;
		_card.IsHitTestVisible = false;
		try
		{
			var previousId = _model.ViewedWord?.Id;
			await action();
			if (previousId == _model.ViewedWord?.Id || _animator.Instant || !IsEffectivelyVisible) return;
			var snapshot = Snapshot();
			if (CreateMotion() is not { } motion)
			{
				snapshot.Dispose();
				return;
			}
			await motion.ExchangeAsync(snapshot);
		}
		finally
		{
			_card.IsHitTestVisible = true;
			_turning = false;
		}
	}

	// The right-hand panels take space first; the card keeps its centre where that space permits.
	private void SizeCard()
	{
		// In the air the card keeps the size it was saved at.
		var room = _stage.Bounds.Size;
		if (_flight is not null || room.Width <= 0)
			return;

		_side.Width = Math.Clamp(room.Width * 0.34, 280, 450);
		var available = Math.Max(0, room.Width - _side.Width - 10);
		var deckWidth = Math.Clamp(available * 0.24, 90, 220);
		var window = TopLevel.GetTopLevel(this);
		var scale = window is null ? 1 : Math.Min(window.Bounds.Width / 1440, Math.Max(0, window.Bounds.Height - ShellView.BarSpace) / 900);
		_navigation.Width = 1440 * scale;
		_navigation.Height = 900 * scale;
		var origin = window is null ? default : _stage.TranslatePoint(default, window) ?? default;
		var tableLeft = window is null ? 0 : (window.Bounds.Width - _navigation.Width) / 2 - origin.X;
		var tableTop = window is null ? 0 : ShellView.BarSpace + (window.Bounds.Height - ShellView.BarSpace - _navigation.Height) / 2 - origin.Y;
		_navigation.Margin = new Thickness(tableLeft, tableTop, 0, 0);
		var navigationTop = tableTop + (Projection.Screen(560, 780).Y - 70) * scale;
		var heightWidth = Math.Max(0, navigationTop - 8) * CardControl.CardWidth / CardControl.CardHeight;
		var width = Math.Min(heightWidth, Math.Min(CardWidth, Math.Max(0, available - deckWidth - 10)));
		var desiredLeft = (room.Width - width) / 2;
		var left = Math.Clamp(desiredLeft, deckWidth + 10, Math.Max(deckWidth + 10, available - width));
		_card.HorizontalAlignment = HorizontalAlignment.Left;
		_card.Margin = new Thickness(left, 0, 0, 0);
		_card.Width = width;
		_card.Height = Math.Max(0, Math.Min(navigationTop - 8, width * CardControl.CardHeight / CardControl.CardWidth));
		if (_card.Height < 450)
		{
			var top = _model.Selected is { } selected && _model.BackOf(selected.Id) == CardBack.Sheets ? 70 : 32;
			_writing.Margin = new Thickness(52, top, 52, 32);
		}
		else
		{
			var top = _model.Selected is { } selected && _model.BackOf(selected.Id) == CardBack.Sheets ? 105 : 55;
			_writing.Margin = new Thickness(60, top, 60, 55);
		}
		PlaceDeck(left, room, deckWidth);
	}

	private void PlaceDeck(double cardLeft, Size room, double fallbackWidth)
	{
		if (TopLevel.GetTopLevel(this) is not { } window || _stage.TranslatePoint(default, window) is not { } origin)
		{
			_preview.Width = fallbackWidth;
			_preview.Height = fallbackWidth * 260 / 340;
			return;
		}

		var size = window.Bounds.Size;
		var scale = Math.Min(size.Width / 1440, (size.Height - ShellView.BarSpace) / 900);
		if (scale <= 0) return;
		var centre = Projection.Screen(270, Look.Current.Scene.PileY);
		var x = (size.Width - 1440 * scale) / 2 + centre.X * scale - origin.X;
		var y = ShellView.BarSpace + (size.Height - ShellView.BarSpace - 900 * scale) / 2 + centre.Y * scale - origin.Y;
		var width = Math.Min(340 * scale, Math.Max(0, cardLeft - 8));
		var height = width * 260 / 340;
		_preview.Width = width;
		_preview.Height = height;
		_preview.Margin = new Thickness(Math.Clamp(x - width / 2, 0, Math.Max(0, cardLeft - width - 8)),
			Math.Clamp(y - height / 2, 0, Math.Max(0, room.Height - height)), 0, 0);
	}

	protected override void Render(string? property)
	{
		if (property == nameof(DecksViewModel.ViewedWord)) _cardScroll.Offset = default;
		// While the card is in the air the deck still shows what it held before it.
		if (property is null or nameof(DecksViewModel.Selected) && _flight is null)
			ShowDecks();

		_cardPosition.Text = _model.CardPosition;
		_cardPosition.IsVisible = _model.IsViewingCard;
		_newCard.IsVisible = _model.IsViewingCard;
		var nextName = _model.IsViewingCard ? Strings.CardNext : Strings.CardEdit;
		((TextBlock)_next.Tag!).Text = nextName;
		Avalonia.Automation.AutomationProperties.SetName(_next, nextName);
		var actionName = _model.IsViewingCard ? Strings.Save : Strings.AddCard;
		((TextBlock)_add.Content!).Text = actionName;
		Avalonia.Automation.AutomationProperties.SetName(_add, actionName);

		var wordMissing = string.IsNullOrWhiteSpace(_model.NewWord.Value);
		Show(_wordError, wordMissing ? _model.AddError : "", Look.Current.Danger);
		Show(_rowsError, wordMissing ? "" : _model.AddError, Look.Current.Danger);
		Show(_added, _model.AddedNote, null);
		((TextBlock)_pin.Content!).Text = _model.PinEntries ? $"✓ {Strings.Pinned}" : Strings.Pin;
		_pin.IsVisible = !_model.IsViewingCard && _model.NewWord.Entries.Count > 1;
		_add.IsEnabled = _model.Selected is not null && !_model.Runner.IsBusy;
		_settings.IsEnabled = _model.Selected is not null;
		_previous.IsEnabled = !_model.Runner.IsBusy && _model.CanBrowsePrevious;
		_next.IsEnabled = !_model.Runner.IsBusy && _model.CanBrowseNext;

		if (_shown != _model.Editing)
			ShowEditor();
	}

	private void ShowDecks()
	{
		ShowCardFace();
		SizeCard();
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
			button.AddHandler(PointerPressedEvent, async (_, e) =>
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

		var selected = _model.Selected;
		var back = selected is null ? "" : Art.BackPicture(_model.BackOf(selected.Id));
		var size = selected?.WordCount > 6 ? "full" : selected?.WordCount > 1 ? "half" : "last";
		_preview.Content = selected is null
			? null
			: new Image { Source = Art.Load(Art.DeckPicture(size, back)), Stretch = Stretch.Uniform };
		_title.Text = selected?.Name ?? Strings.ChooseDeck;
		_count.Text = selected is null ? "" : DeckTiles.Cards(selected.WordCount);
		_details.Text = selected is null
			? Strings.CreateDeckFirst
			: AlgorithmPresentation.Find(selected.AlgorithmCode)?.Name() ?? selected.AlgorithmCode;
		_languages.Content = selected is null ? null : DeckLanguages(selected);
	}

	private Control DeckLanguages(DictionaryDto deck)
	{
		var source = LanguageInput.Create(deck.LanguageCode, code => _ = _model.SetDeckLanguageAsync(false, code));
		var target = LanguageInput.Create(deck.TranslationLanguageCode, code => _ = _model.SetDeckLanguageAsync(true, code));
		Avalonia.Automation.AutomationProperties.SetName(source, Strings.LanguageLabel);
		Avalonia.Automation.AutomationProperties.SetName(target, Strings.TranslationLanguage);
		return Widgets.Column(8, Widgets.Field(Strings.LanguageLabel, source), Widgets.Field(Strings.TranslationLanguage, target));
	}

	private async Task AddAsync()
	{
		if (_flight is not null)
			return;

		await _model.AddWordAsync();
		if (_model.AddError.Length == 0 && _flight is null)
			_word.Focus();
	}

	private void Fly(string word, string translation)
	{
		if (_animator.Instant || !IsEffectivelyVisible || _card.Bounds.Width <= 0 || _card.Bounds.Height <= 0) return;
		var snapshot = Snapshot();
		if (CreateMotion() is not { } motion)
		{
			snapshot.Dispose();
			return;
		}
		_ = motion.SendAsync(snapshot);
	}

	private RenderTargetBitmap Snapshot()
	{
		_card.UpdateLayout();
		var size = new PixelSize((int)Math.Ceiling(_card.Bounds.Width), (int)Math.Ceiling(_card.Bounds.Height));
		var snapshot = new RenderTargetBitmap(size);
		snapshot.Render(_card);
		return snapshot;
	}

	private DeckCardMotion? CreateMotion()
	{
		if (_card.TranslatePoint(default, _overlay) is not { } from || _preview.TranslatePoint(default, _overlay) is not { } to
			|| _overlay.Bounds.Width <= 0 || _overlay.Bounds.Height <= 0) return null;

		var back = _model.Selected is { } selected ? Art.BackPicture(_model.BackOf(selected.Id)) : Art.BackPicture(CardBack.Classic);
		var motion = new DeckCardMotion(_animator, _overlay.Bounds.Size, new Rect(from, _card.Bounds.Size), new Rect(to, _preview.Bounds.Size), back, MotionFinished);
		_flight = motion;
		_overlay.Children.Add(motion);
		Lock(true);
		return motion;
	}

	private void MotionFinished()
	{
		Bump();
		Landed();
	}

	private void Lock(bool locked)
	{
		_card.Opacity = locked ? 0 : 1;
		if (!locked) _card.RenderTransform = null;
		_card.IsEnabled = _side.IsEnabled = _navigation.IsEnabled = _preview.IsEnabled = !locked;
	}

	// The deck takes the card: it shows the new count and gives a little under it.
	private void Bump()
	{
		var flight = _flight;
		_flight = null;
		ShowDecks();
		_flight = flight;
		_preview.RenderTransform = Avalonia.Media.Transformation.TransformOperations.Parse("scale(1.1)");
		_preview.Transitions = null;
		Avalonia.Threading.Dispatcher.UIThread.Post(() =>
		{
			_preview.Transitions = [new Avalonia.Animation.TransformOperationsTransition { Property = RenderTransformProperty, Duration = TimeSpan.FromMilliseconds(260) }];
			_preview.RenderTransform = Avalonia.Media.Transformation.TransformOperations.Parse("scale(1)");
		}, Avalonia.Threading.DispatcherPriority.Loaded);
	}

	private void Landed()
	{
		if (_flight is not { } flight)
			return;

		_flight = null;
		_overlay.Children.Remove(flight);
		Lock(false);
		SizeCard();
		Render(nameof(DecksViewModel.Selected));
		if (IsEffectivelyVisible)
			_word.Focus();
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

	private void ShowCardFace()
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

	private void ShowEditor()
	{
		_shown = _model.Editing;
		_overlay.Children.Clear();
		if (_shown is not { } draft)
			return;

		_overlay.Children.Add(new Modal(Editor(draft), 820, () => _ = _model.CancelEditAsync(), () => _ = _model.SaveDeckAsync(), dismissOnBackdrop: true));
	}

	private Control Editor(DeckDraft draft)
	{
		var name = Widgets.Input(draft, nameof(DeckDraft.Name), null, ValidationLimits.DictionaryNameLength);
		ToolTip.SetTip(name, Strings.DeckNameHint);

		var language = LanguageInput.Create(draft.Language, code => draft.Language = code ?? "");
		var translationLanguage = LanguageInput.Create(draft.TranslationLanguage, code => draft.TranslationLanguage = code ?? "");

		var scheduled = Widgets.Field(Strings.NewWordsPerDay, NewWords(draft));
		var algorithm = new ContentControl { HorizontalContentAlignment = HorizontalAlignment.Stretch };
		void ShowAlgorithm()
		{
			algorithm.Content = AlgorithmChoice(_model.Algorithms.FirstOrDefault(item => item.Code == draft.Algorithm), false, () => PickAlgorithm(draft, ShowAlgorithm));
			scheduled.IsVisible = _model.Algorithms.FirstOrDefault(item => item.Code == draft.Algorithm)?.HasSchedule == true;
		}

		ToolTip.SetTip(language, Strings.DeckLanguageHint);
		ToolTip.SetTip(algorithm, Strings.DeckAlgorithmHint);
		ToolTip.SetTip(scheduled, Strings.NewWordsPerDayHint);
		ShowAlgorithm();

		var error = Widgets.Text("", 14, Look.Current.Danger, wrap: true);
		var save = Widgets.Button(draft.Id is null ? Strings.Add : Strings.Save, () => _ = _model.SaveDeckAsync(), ButtonKind.Primary);
		var cancel = Widgets.Button(Strings.Cancel, () => _ = _model.CancelEditAsync());
		var actions = Widgets.Row(10, cancel, save);
		actions.HorizontalAlignment = HorizontalAlignment.Right;
		var footer = new Panel { Children = { actions } };
		if (draft.Id is not null)
		{
			var delete = Widgets.Button(Strings.Delete, () => _ = _model.DeleteDeckAsync(), ButtonKind.Danger);
			delete.HorizontalAlignment = HorizontalAlignment.Left;
			footer.Children.Add(delete);
		}

		void ShowError(object? sender, PropertyChangedEventArgs? e)
		{
			error.Text = draft.Error;
			error.IsVisible = draft.Error.Length > 0;
		}

		draft.PropertyChanged += ShowError;
		ShowError(null, null);

		var body = Widgets.Column(12,
			Widgets.Field(Strings.NameLabel, name),
			Widgets.Field(Strings.LanguageLabel, language),
			Widgets.Field(Strings.TranslationLanguage, translationLanguage),
			Widgets.Field(Strings.AlgorithmLabel, algorithm),
			scheduled,
			Widgets.Field(Strings.CardKindHeading, new CardStyleChoice(() => draft.Back, back => draft.Back = back, large: false, animator: _animator)),
			Widgets.Field(Strings.FaceForPlayingCards, FacePicker.Create(draft.Face, face => draft.Face = face, _animator)),
			Widgets.Field(Strings.DeckColor, Colours(draft)),
			error);
		var close = Widgets.Button("×", () => _ = _model.CancelEditAsync(), ButtonKind.Danger, Strings.TrainingHelpClose);
		close.Width = close.Height = 40;
		close.Padding = default;
		close.CornerRadius = new CornerRadius(20);
		close.HorizontalAlignment = HorizontalAlignment.Right;
		var heading = new Grid { Children = { Widgets.Heading(draft.Id is null ? Strings.AddDictionaryDialogTitle : Strings.DeckSettings, 24), close } };
		return Widgets.Column(18,
			heading,
			EditorScroll(body),
			footer);
	}

	private static ScrollViewer EditorScroll(Control body)
	{
		var scroll = new ScrollViewer { Content = body, MaxHeight = 700, Padding = new Thickness(0, 0, 8, 0) };
		TopLevel? top = null;
		void Resize(object? sender, SizeChangedEventArgs e)
		{
			if (top is not null) scroll.MaxHeight = Math.Clamp(top.Bounds.Height - 300, 160, 700);
		}

		scroll.AttachedToVisualTree += (_, _) =>
		{
			top = TopLevel.GetTopLevel(scroll);
			if (top is null) return;
			top.SizeChanged += Resize;
			scroll.MaxHeight = Math.Clamp(top.Bounds.Height - 300, 160, 700);
		};
		scroll.DetachedFromVisualTree += (_, _) =>
		{
			if (top is not null) top.SizeChanged -= Resize;
			top = null;
		};
		return scroll;
	}

	// Lies over the editor; closing it leaves the rest of the draft as it was.
	private void PickAlgorithm(DeckDraft draft, Action chosen)
	{
		Modal? picker = null;
		void Close() => _overlay.Children.Remove(picker!);

		var choices = Widgets.Column(10, [.. _model.Algorithms.Select(item => AlgorithmChoice(item, item.Code == draft.Algorithm, () =>
		{
			draft.Algorithm = item.Code;
			Close();
			chosen();
		}))]);
		var cancel = Widgets.Button(Strings.Cancel, Close);
		cancel.HorizontalAlignment = HorizontalAlignment.Right;
		picker = new Modal(Widgets.Column(18,
			Widgets.Heading(Strings.AlgorithmPickTitle, 24),
			new ScrollViewer { Content = choices, MaxHeight = 480 },
			cancel), 520, Close);
		_overlay.Children.Add(picker);
	}

	/// <summary>An algorithm with what it does, as one button.</summary>
	private static Button AlgorithmChoice(AlgorithmInfo? item, bool selected, Action click)
	{
		var wording = AlgorithmPresentation.Find(item?.Code);
		var name = wording?.Name() ?? item?.DisplayName ?? "";
		var kind = selected ? ButtonKind.Primary : ButtonKind.Secondary;
		var ink = Widgets.Foreground(kind);
		var button = Widgets.Button(Widgets.Column(4,
			Widgets.Text(name, 16, ink, serif: true),
			Widgets.Text(wording?.Summary() ?? item?.Description ?? "", 13, ink, wrap: true)), click, kind, name);
		button.HorizontalAlignment = HorizontalAlignment.Stretch;
		button.HorizontalContentAlignment = HorizontalAlignment.Left;
		button.Padding = new Thickness(16, 12);
		return button;
	}

	private static NumericUpDown NewWords(DeckDraft draft)
	{
		var input = new NumericUpDown
		{
			Minimum = 0,
			Maximum = ValidationLimits.MaxNewWordsPerDay,
			Increment = 5,
			FormatString = "0",
			Value = draft.NewWordsPerDay,
		};
		input.ValueChanged += (_, _) => draft.NewWordsPerDay = (int)(input.Value ?? 0);
		return input;
	}

	private static Control Colours(DeckDraft draft)
	{
		var swatches = Swatches(draft, out var redraw);
		return Widgets.Column(12, swatches, CustomColour(draft, redraw));
	}

	private static Control Swatches(DeckDraft draft, out Action redraw)
	{
		var panel = new WrapPanel { ItemSpacing = 8, LineSpacing = 8 };
		void Draw()
		{
			panel.Children.Clear();
			// A colour chosen elsewhere stays among the choices.
			var colours = DecksViewModel.Palette.Contains(draft.Color) ? DecksViewModel.Palette : [.. DecksViewModel.Palette, draft.Color];
			foreach (var colour in colours)
			{
				var mark = Widgets.Text(colour == draft.Color ? "✓" : " ", 16, Avalonia.Media.Colors.White);
				var swatch = Widgets.Button(mark, () => { draft.Color = colour; Draw(); }, ButtonKind.Secondary, string.Format(Strings.ColorButton, $"#{colour:X6}"));
				swatch.Background = Look.Brush(DeckTiles.ColourOf(colour));
				swatch.Width = swatch.MinHeight = 40;
				swatch.Padding = default;
				panel.Children.Add(swatch);
			}
		}

		Draw();
		redraw = Draw;
		return panel;
	}

	/// <summary>Any colour at all: a slide along the hues, or its code typed in.</summary>
	private static Control CustomColour(DeckDraft draft, Action chosen)
	{
		var sample = new Border { Width = 40, Height = 40, CornerRadius = new CornerRadius(10), BorderThickness = new Thickness(1), BorderBrush = Look.Brush(Look.Current.Edge) };
		var hue = new Slider { Minimum = 0, Maximum = 359, Width = 220, VerticalAlignment = VerticalAlignment.Center };
		var code = new TextBox { Width = 110, MaxLength = 7, MinHeight = 38, VerticalAlignment = VerticalAlignment.Center };
		Avalonia.Automation.AutomationProperties.SetName(hue, Strings.CustomColor);
		Avalonia.Automation.AutomationProperties.SetName(code, Strings.CustomColor);

		var showing = false;
		void ShowColour()
		{
			showing = true;
			var colour = DeckTiles.ColourOf(draft.Color);
			sample.Background = Look.Brush(colour);
			hue.Value = colour.ToHsv().H;
			code.Text = $"#{draft.Color:X6}";
			showing = false;
		}

		hue.ValueChanged += (_, _) =>
		{
			if (showing)
				return;

			// Deep enough for the pale writing on the band to read.
			var colour = new HsvColor(1, hue.Value, 0.72, 0.56).ToRgb();
			draft.Color = (colour.R << 16) | (colour.G << 8) | colour.B;
			showing = true;
			sample.Background = Look.Brush(colour);
			code.Text = $"#{draft.Color:X6}";
			showing = false;
			chosen();
		};
		code.TextChanged += (_, _) =>
		{
			if (showing || code.Text is not ['#', .. var digits] || digits.Length != 6
				|| !int.TryParse(digits, System.Globalization.NumberStyles.HexNumber, null, out var value))
				return;

			draft.Color = value;
			ShowColour();
			chosen();
		};
		draft.PropertyChanged += (_, e) =>
		{
			if (e.PropertyName == nameof(DeckDraft.Color) && !showing)
				ShowColour();
		};

		ShowColour();
		return Widgets.Column(5, Widgets.Muted(Strings.CustomColor), Widgets.Row(10, sample, hue, code));
	}
}
