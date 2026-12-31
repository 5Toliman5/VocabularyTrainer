using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Common;
using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.Presentation;
using VocabularyTrainer.Presentation.Resources;
using VocabularyTrainer.Presentation.Settings;
using VocabularyTrainer.Ui.Styling;
using VocabularyTrainer.Ui.Training;

namespace VocabularyTrainer.Ui.Views;

/// <summary>The decks on the left, the card being written in the middle and the chosen deck on the right.</summary>
internal sealed class DecksView : ScreenView
{
	// The standard card and how many lines it holds.
	private const double CardWidth = 520, CardHeight = 420, LineHeight = 48;
	private const int Lines = 3;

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
	private readonly ContentControl _preview = new() { HorizontalContentAlignment = HorizontalAlignment.Center, MaxWidth = 340 };
	private readonly TextBlock _title = Widgets.Heading("", 22);
	private readonly TextBlock _count = Widgets.Text("", 15);
	private readonly TextBlock _details = Widgets.Muted("", wrap: true);
	private readonly TextBlock _wordError = Note();
	private readonly TextBlock _rowsError = Note();
	private readonly TextBlock _added = Note();
	private readonly StackPanel _suggestionResults = new() { Spacing = 6 };
	private ComboBox? _suggestionLanguage;
	private bool _syncingSuggestionLanguage;
	private readonly TextBlock _suggestionStatus = Widgets.Muted("", wrap: true);
	private Button? _findSuggestions;
	private readonly Button _newDeck;
	private readonly Button _settings;
	private readonly Button _add;
	private readonly Button _pin;
	private readonly TextBox _word;
	private readonly Grid _card;
	private readonly Panel _stage = new();
	private readonly EntryRows _rows;
	private readonly Control _left;
	private readonly Panel _root = new();
	private readonly Panel _overlay = new();
	private DeckDraft? _shown;
	private CardFlight? _flight;

	public DecksView(DecksViewModel model, Animator animator, CardFace face = CardFace.Medallions)
	{
		_model = model;
		_animator = animator;
		_face = Art.FacePicture(face);
		Watch(model, model.Runner);

		_newDeck = Widgets.Button($"+ {Strings.NewDeck}", model.NewDeck);
		ToolTip.SetTip(_newDeck, Strings.NewDeckHint);
		var list = new ScrollViewer { Content = _decks, Padding = new Thickness(0, 2, 10, 2) };
		ToolTip.SetTip(list, Strings.DeckListHint);
		var listRows = Widgets.Rows("*,Auto", list, _newDeck);
		listRows.RowSpacing = 12;
		_left = Widgets.Panel(listRows, 12);

		_word = Widgets.Input(model.NewWord, nameof(WordDraft.Value), Strings.WordHint, ValidationLimits.WordLength);
		_word.FontSize = 22;
		_word.MinHeight = 48;
		ToolTip.SetTip(_word, Strings.InputWordHint);

		_addRow = Ghost(Strings.AddEntry, () => { });
		_rows = new EntryRows(model.NewWord, newCard: true, add: _addRow);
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
		var form = Widgets.Column(16, word, Widgets.Column(8, _translationLabel, _rows, _rowsError));
		var actions = Widgets.Columns("Auto,Auto,*,Auto", 10, _addRow, _pin, new Panel(), _add);
		var writing = Widgets.Rows("*,Auto", new ScrollViewer { Content = form, Padding = new Thickness(0, 0, 8, 0) }, Widgets.Column(8, _added, actions));
		writing.RowSpacing = 12;
		writing.Margin = new Thickness(60, 55, 60, 55);
		Dress(writing, ((ISolidColorBrush)ink).Color);
		_writing = writing;
		_card = new Grid { Children = { _cardArt, writing }, VerticalAlignment = VerticalAlignment.Top };
		_stage.Children.Add(_card);
		_stage.SizeChanged += (_, _) => SizeCard();
		_card.Margin = new Thickness(0, 0, 0, 12);

		// Enter adds the card from any field.
		_card.AddHandler(KeyDownEvent, (_, e) =>
		{
			if (e.Key == Key.Enter && (e.KeyModifiers.HasFlag(KeyModifiers.Control) || e.Source is TextBox))
			{
				e.Handled = true;
				_ = AddAsync();
			}
		}, Avalonia.Interactivity.RoutingStrategies.Tunnel);

		_settings = Widgets.Button($"⚙  {Strings.DeckSettings}", model.EditDeck);
		ToolTip.SetTip(_preview, Strings.DeckListHint);
		_preview.AddHandler(PointerPressedEvent, (_, e) =>
		{
			if (!e.GetCurrentPoint(_preview).Properties.IsRightButtonPressed || _model.Selected is null) return;

			e.Handled = true;
			_model.EditDeck();
		}, Avalonia.Interactivity.RoutingStrategies.Tunnel);
		_title.TextWrapping = TextWrapping.Wrap;
		_title.TextAlignment = _count.TextAlignment = _details.TextAlignment = TextAlignment.Center;
		var language = new ComboBox { ItemsSource = LanguageChoice.All().Where(item => item.Code is "en" or "ru" or "de" or "es").ToArray(), HorizontalAlignment = HorizontalAlignment.Stretch };
		_suggestionLanguage = language;
		language.SelectionChanged += (_, _) =>
		{
			if (!_syncingSuggestionLanguage)
				_model.SuggestionLanguage = (language.SelectedItem as LanguageChoice)?.Code ?? "";
		};
		_findSuggestions = Widgets.Button(Strings.SuggestionFind, () => _ = _model.Runner.ReportAsync(_model.FindSuggestionsAsync));
		var suggestions = Widgets.Column(6, Widgets.Text(Strings.SuggestionTitle), language, Widgets.Muted(Strings.SuggestionPrivacy, wrap: true), _findSuggestions, _suggestionStatus, _suggestionResults);
		suggestions.IsVisible = model.SuggestionsAvailable;
		var chosen = Widgets.Column(10, _preview, _title, _count, _details, _settings, suggestions);
		var right = Widgets.Panel(new ScrollViewer { Content = chosen }, 16);
		right.VerticalAlignment = VerticalAlignment.Stretch;

		var header = Widgets.Column(2, Widgets.Heading(Strings.DecksPage), Widgets.Muted(Strings.DecksSubtitle, wrap: true));
		var plate = Art.Plate(header, new Thickness(18, 8));
		plate.HorizontalAlignment = HorizontalAlignment.Left;
		var columns = Widgets.Columns("*,3.4*,1.1*", 18, _left, _stage, right);
		// The side columns stay narrow, so that the card has its full width.
		(columns.ColumnDefinitions[0].MinWidth, columns.ColumnDefinitions[0].MaxWidth) = (190, 260);
		(columns.ColumnDefinitions[2].MinWidth, columns.ColumnDefinitions[2].MaxWidth) = (210, 290);
		var page = Widgets.Rows("Auto,*", plate, columns);
		page.RowSpacing = 16;
		page.Margin = new Thickness(24, 20);
		_root.Children.Add(page);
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

	// The card is of one size; it grows downwards only when the lines no longer fit.
	private void SizeCard()
	{
		// In the air the card keeps the size it was saved at.
		var room = _stage.Bounds.Size;
		if (_flight is not null || room.Width <= 0)
			return;

		var over = Math.Max(0, _model.NewWord.Entries.Count - Lines);
		_card.Width = Math.Min(room.Width, CardWidth);
		_card.Height = Math.Min(room.Height - _card.Margin.Bottom, CardHeight + over * LineHeight);
	}

	protected override void Render(string? property)
	{
		if (_suggestionLanguage is { } choices && property is null or nameof(DecksViewModel.Selected))
		{
			var code = _model.SuggestionLanguage;
			var supported = LanguageChoice.All().Where(item => item.Code is "en" or "ru" or "de" or "es").ToList();
			var chosen = supported.FirstOrDefault(item => item.Code.Equals(code, StringComparison.OrdinalIgnoreCase));
			if (chosen is null && code.Length > 0)
			{
				chosen = new LanguageChoice(code, LanguageChoice.NameOf(code));
				supported.Insert(0, chosen);
			}

			_syncingSuggestionLanguage = true;
			choices.ItemsSource = supported;
			choices.SelectedItem = chosen;
			_syncingSuggestionLanguage = false;
		}

		// While the card is in the air the deck still shows what it held before it.
		if (property is null or nameof(DecksViewModel.Selected) && _flight is null)
			ShowDecks();

		_suggestionStatus.Text = _model.SuggestionMessage;
		_suggestionResults.Children.Clear();
		foreach (var option in _model.Suggestions)
		{
			var name = option.IsApproximate ? $"{option.Text} ({Strings.SuggestionApproximate})" : option.Text;
			var description = option.Meaning is { Length: > 0 } ? $"{name} — {option.Meaning}" : name;
			var select = Widgets.Button(description, () => _model.UseSuggestion(option));
			((TextBlock)select.Content!).TextWrapping = TextWrapping.Wrap;
			ToolTip.SetTip(select, option.SourceUrl);
			_suggestionResults.Children.Add(select);
		}
		if (_findSuggestions is not null) _findSuggestions.IsEnabled = !_model.SuggestionsBusy;

		var wordMissing = string.IsNullOrWhiteSpace(_model.NewWord.Value);
		Show(_wordError, wordMissing ? _model.AddError : "", Look.Current.Danger);
		Show(_rowsError, wordMissing ? "" : _model.AddError, Look.Current.Danger);
		Show(_added, _model.AddedNote, null);
		((TextBlock)_pin.Content!).Text = _model.PinEntries ? $"✓ {Strings.Pinned}" : Strings.Pin;
		_pin.IsVisible = _model.NewWord.Entries.Count > 1;
		_add.IsEnabled = _model.Selected is not null && !_model.Runner.IsBusy;
		_settings.IsEnabled = _model.Selected is not null;

		if (_shown != _model.Editing)
			ShowEditor();
	}

	private void ShowDecks()
	{
		ShowCardFace();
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
			button.AddHandler(PointerPressedEvent, (_, e) =>
			{
				if (!e.GetCurrentPoint(button).Properties.IsRightButtonPressed) return;

				e.Handled = true;
				_model.Select(deck.Id);
				_model.EditDeck();
			}, Avalonia.Interactivity.RoutingStrategies.Tunnel);
			if (_model.Selected?.Id == deck.Id)
			{
				button.BorderBrush = Look.Brush(Look.Current.Accent);
				button.Background = Look.Brush(Color.Parse("#30000000"));
			}

			_decks.Children.Add(button);
		}

		var selected = _model.Selected;
		_preview.Content = selected is null
			? null
			: DeckArt.Stack(DeckTiles.ColourOf(selected.ColorRgb), selected.WordCount, selected.Name, _model.BackOf(selected.Id));
		_title.Text = selected?.Name ?? Strings.ChooseDeck;
		_count.Text = selected is null ? "" : DeckTiles.Cards(selected.WordCount);
		_details.Text = selected is null
			? Strings.CreateDeckFirst
			: $"{LanguageChoice.NameOf(selected.LanguageCode)}\n{AlgorithmPresentation.Find(selected.AlgorithmCode)?.Name() ?? selected.AlgorithmCode}";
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
		if (_animator.Instant || !IsEffectivelyVisible
			|| _card.TranslatePoint(default, _overlay) is not { } from
			|| _preview.TranslatePoint(default, _overlay) is not { } to)
			return;

		var back = _model.Selected is { } selected ? _model.BackOf(selected.Id) : CardBack.Classic;
		var flight = new CardFlight(new Rect(from, _card.Bounds.Size), new Rect(to, _preview.Bounds.Size),
			word, translation, Art.FacePicture(_model.FaceOf(_model.Selected?.Id)), back, Bump, Landed);
		_flight = flight;
		_overlay.Children.Add(flight);
		Lock(true);
		_ = flight.RunAsync(_animator);
	}

	private void Lock(bool locked)
	{
		_card.Opacity = locked ? 0 : 1;
		_card.IsEnabled = _left.IsEnabled = !locked;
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
		var face = back == CardBack.Sheets ? "card-face-typewriter" : Art.FacePicture(_model.FaceOf(_model.Selected?.Id));
		var writing = back switch
		{
			CardBack.Paper => Art.PaperWriting,
			CardBack.Sheets => Art.SheetWriting,
			_ => Art.WritingOf(face),
		};
		(_cardWordInk, _, _cardLabelInk, _) = writing;
		_writing.Margin = back == CardBack.Sheets ? new Thickness(60, 105, 60, 55) : new Thickness(60, 55, 60, 55);
		_darkCard = back is not (CardBack.Paper or CardBack.Sheets) && face is "card-face-blueprint" or "card-face-royal";
		_wordLabel.Foreground = _translationLabel.Foreground = _cardLabelInk;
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

		_overlay.Children.Add(new Modal(Editor(draft), 560, () => _ = _model.CancelEditAsync(), () => _ = _model.SaveDeckAsync()));
	}

	private Control Editor(DeckDraft draft)
	{
		var name = Widgets.Input(draft, nameof(DeckDraft.Name), null, ValidationLimits.DictionaryNameLength);
		ToolTip.SetTip(name, Strings.DeckNameHint);

		var languages = LanguageChoice.All();
		var language = new AutoCompleteBox
		{
			ItemsSource = languages,
			Text = languages.FirstOrDefault(choice => choice.Code == draft.Language)?.Name ?? "",
			FilterMode = AutoCompleteFilterMode.Contains,
			MinimumPrefixLength = 0,
			MaxDropDownHeight = 240,
			PlaceholderText = Strings.NoLanguage,
		};
		language.TextChanged += (_, _) => draft.Language = languages
			.FirstOrDefault(choice => string.Equals(choice.Name, language.Text, StringComparison.CurrentCultureIgnoreCase))?.Code ?? "";
		var translationLanguage = new AutoCompleteBox
		{
			ItemsSource = languages,
			Text = languages.FirstOrDefault(choice => choice.Code == draft.TranslationLanguage)?.Name ?? "",
			FilterMode = AutoCompleteFilterMode.Contains,
			MinimumPrefixLength = 0,
			MaxDropDownHeight = 240,
			PlaceholderText = Strings.NoLanguage,
		};
		translationLanguage.TextChanged += (_, _) => draft.TranslationLanguage = languages
			.FirstOrDefault(choice => string.Equals(choice.Name, translationLanguage.Text, StringComparison.CurrentCultureIgnoreCase))?.Code ?? "";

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
		return Widgets.Column(18,
			Widgets.Heading(draft.Id is null ? Strings.AddDictionaryDialogTitle : Strings.DeckSettings, 24),
			EditorScroll(body),
			footer);
	}

	private static ScrollViewer EditorScroll(Control body)
	{
		var scroll = new ScrollViewer { Content = body, MaxHeight = 540, Padding = new Thickness(0, 0, 8, 0) };
		TopLevel? top = null;
		void Resize(object? sender, SizeChangedEventArgs e)
		{
			if (top is not null) scroll.MaxHeight = Math.Clamp(top.Bounds.Height - 270, 160, 540);
		}

		scroll.AttachedToVisualTree += (_, _) =>
		{
			top = TopLevel.GetTopLevel(scroll);
			if (top is null) return;
			top.SizeChanged += Resize;
			scroll.MaxHeight = Math.Clamp(top.Bounds.Height - 270, 160, 540);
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
