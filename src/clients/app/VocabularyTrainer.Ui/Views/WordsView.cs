using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Common;
using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.Presentation;
using VocabularyTrainer.Presentation.Resources;
using VocabularyTrainer.Presentation.Settings;
using VocabularyTrainer.Ui.Styling;
using VocabularyTrainer.Ui.Training;

namespace VocabularyTrainer.Ui.Views;

/// <summary>Every word, with search, filters, sorting, details, editing and deleting.</summary>
internal sealed class WordsView : ScreenView
{
	private const string Widths = "*,*,120,100,110";

	private readonly WordsViewModel _model;
	private readonly string _face;
	private readonly UiSettings? _settings;
	private readonly DeckBacks? _backs;
	private readonly Panel _cardArt = new() { IsHitTestVisible = false };
	private readonly PronunciationPlayer? _pronunciation;
	private readonly PronunciationControls _pronunciationControls = new();
	private readonly DispatcherTimer _audioClock = new() { Interval = TimeSpan.FromMilliseconds(150) };
	private readonly ListBox _list = new() { Background = null, SelectionMode = SelectionMode.Single };
	private readonly Grid _header = new() { ColumnDefinitions = ColumnDefinitions.Parse(Widths), ColumnSpacing = 10, Margin = new Thickness(12, 0, 24, 0) };
	private readonly WrapPanel _chips = new() { ItemSpacing = 8, LineSpacing = 8 };
	private readonly ComboBox _deck = new() { MinHeight = 38, Width = 180 };
	private readonly ComboBox _language = new() { MinHeight = 38, Width = 150 };
	private readonly ComboBox _range = new() { MinHeight = 38, Width = 150 };
	private readonly CalendarDatePicker _from = new() { Width = 170, MinHeight = 38 };
	private readonly CalendarDatePicker _to = new() { Width = 170, MinHeight = 38 };
	private readonly Control _dates;
	private readonly TextBlock _dateError = Widgets.Text("", 14, Look.Current.Danger);
	private readonly TextBlock _status = Widgets.Muted("");
	private readonly TextBlock _filterHint = Widgets.Text("", 13, Look.Current.Accent, wrap: true);
	private readonly TextBlock _message = Widgets.Text("", 18, serif: true, wrap: true);
	private readonly Button _retry;
	private readonly Button _more;
	private readonly StackPanel _details = new() { Spacing = 10 };
	private readonly Panel _overlay = new();
	private readonly Grid _body = new();
	private readonly Grid _filterRow = new() { ColumnSpacing = 16 };
	private readonly Button _detailsToggle;
	private Control _tablePanel = null!;
	private Control _detailsPanel = null!;
	private bool _showCompactDetails;
	private IReadOnlyList<WordDto>? _shownItems;
	private WordDraft? _shownEditor;
	private bool _syncing;

	public WordsView(WordsViewModel model, PronunciationPlayer? pronunciation = null, CardFace face = CardFace.Medallions, DeckBacks? backs = null, UiSettings? settings = null)
	{
		_model = model;
		_settings = settings;
		_face = Art.FaceOnTable(face);
		_backs = backs;
		_pronunciation = pronunciation;
		_pronunciationControls.SpeakerClicked += () => _pronunciation?.Toggle();
		_pronunciationControls.ReplayClicked += () => _pronunciation?.Replay();
		_audioClock.Tick += (_, _) => { if (IsVisible) _pronunciation?.RefreshPlayback(); };
		Watch(model);

		var search = Widgets.Input(model, nameof(WordsViewModel.Search), Strings.SearchWords, ValidationLimits.TranslationLength);
		search.MinWidth = 240;
		search.KeyDown += (_, e) =>
		{
			if (e.Key == Key.Enter)
				_ = model.ApplyAsync();
		};

		_deck.ItemTemplate = new FuncDataTemplate<int>((id, _) => Widgets.Text(id == 0 ? Strings.AllDecks : model.Decks.FirstOrDefault(deck => deck.Id == id)?.Name ?? ""));
		_deck.SelectionChanged += (_, _) => { if (!_syncing && _deck.SelectedItem is int id) model.DeckId = id == 0 ? null : id; };
		_language.ItemTemplate = new FuncDataTemplate<string>((code, _) => Widgets.Text(string.IsNullOrEmpty(code) ? Strings.AllLanguages : LanguageChoice.NameOf(code)));
		_language.SelectionChanged += (_, _) => { if (!_syncing && _language.SelectedItem is string code) model.Language = code; };
		_range.ItemTemplate = new FuncDataTemplate<QuickDates>((range, _) => Widgets.Text(range switch
		{
			QuickDates.Today => Strings.Today,
			QuickDates.Last7Days => Strings.Last7Days,
			QuickDates.Last30Days => Strings.Last30Days,
			QuickDates.Custom => Strings.CustomDates,
			_ => Strings.AnyTime,
		}));
		_range.ItemsSource = Enum.GetValues<QuickDates>();
		_range.SelectedIndex = 0;
		_range.SelectionChanged += (_, _) =>
		{
			if (_syncing || _range.SelectedItem is not QuickDates range)
				return;

			_dates!.IsVisible = range == QuickDates.Custom;
			_ = model.QuickFilterAsync(range);
		};
		Label(_deck, Strings.FilterByDeck);
		Label(_language, Strings.FilterByLanguage);
		Label(_range, Strings.QuickDateFilter);
		Label(_from, Strings.AddedFromDate);
		Label(_to, Strings.AddedToDate);
		_from.SelectedDateChanged += (_, _) => { if (!_syncing) model.DateFrom = _from.SelectedDate; };
		_to.SelectedDateChanged += (_, _) => { if (!_syncing) model.DateTo = _to.SelectedDate; };

		var apply = Widgets.Tip(Widgets.Button(Strings.Search, () => _ = model.ApplyAsync(), ButtonKind.Primary), Strings.ApplyFiltersHint);
		var reset = Widgets.Tip(Widgets.Button(Strings.Reset, () => _ = model.ResetAsync()), Strings.ResetHint);
		Widgets.Tip(search, Strings.SearchBoxHint);
		Widgets.Tip(_deck, Strings.FilterDeckHint);
		Widgets.Tip(_language, Strings.FilterLanguageHint);
		Widgets.Tip(_range, Strings.QuickDatesHint);
		Widgets.Tip(_from, Strings.DateFromHint);
		Widgets.Tip(_to, Strings.DateToHint);
		_detailsToggle = Widgets.Button(Strings.WordDetails, ToggleDetails);
		_detailsToggle.HorizontalAlignment = HorizontalAlignment.Left;
		var filters = Widgets.Wrap(10, search, _deck, _language, _range, apply, reset, _detailsToggle);
		_dates = Widgets.Wrap(10, Widgets.Row(8, Widgets.Muted(Strings.From), _from), Widgets.Row(8, Widgets.Muted(Strings.To), _to));
		_dates.IsVisible = false;

		_list.ItemTemplate = new FuncDataTemplate<WordDto>((word, _) => word is null ? null : Row(word));
		_list.Styles.Add(new Style(selector => selector.OfType<ListBoxItem>())
		{
			Setters = { new Setter(ListBoxItem.PaddingProperty, new Thickness(0)), new Setter(ListBoxItem.HorizontalContentAlignmentProperty, HorizontalAlignment.Stretch) },
		});
		_list.SelectionChanged += (_, _) =>
		{
			if (!_syncing && _list.SelectedItem is WordDto word && word.Id != model.Selected?.Id)
				_ = model.SelectAsync(word);
		};
		_list.DoubleTapped += (_, _) => _ = model.EditAsync();
		_list.AddHandler(ScrollViewer.ScrollChangedEvent, OnScrolled);
		Label(_list, Strings.WordsList);

		_retry = Widgets.Button(Strings.Retry, () => _ = model.RetryAsync(), ButtonKind.Primary);
		_more = Widgets.Tip(Widgets.Button(Strings.LoadMore, () => _ = model.LoadMoreAsync()), Strings.LoadMoreHint);
		var footer = Widgets.Columns("*,Auto,Auto", 10, _status, _retry, _more);
		_status.VerticalAlignment = VerticalAlignment.Center;
		_message.HorizontalAlignment = HorizontalAlignment.Center;
		_message.VerticalAlignment = VerticalAlignment.Center;
		_message.TextAlignment = Avalonia.Media.TextAlignment.Center;
		_message.Margin = new Thickness(30);

		var table = Widgets.Rows("Auto,*,Auto", _header, new Panel { Children = { _list, _message } }, footer);
		table.RowSpacing = 8;
		_tablePanel = Widgets.Panel(table, 12);
		var card = new Grid { Margin = new Thickness(10), MinHeight = 300, MaxWidth = 700, VerticalAlignment = VerticalAlignment.Top };
		card.SizeChanged += (_, e) => card.MinHeight = Math.Max(300, e.NewSize.Width * CardControl.CardHeight / CardControl.CardWidth);
		card.Children.Add(_cardArt);
		_details.Margin = new Thickness(42);
		card.Children.Add(_details);
		_detailsPanel = new ScrollViewer { Content = card, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled };
		_body.ColumnSpacing = 16;
		_body.HorizontalAlignment = HorizontalAlignment.Stretch;
		_body.Children.Add(_tablePanel);
		_body.Children.Add(_detailsPanel);
		SizeChanged += (_, _) => ArrangeBody();
		ArrangeBody();

		var titles = Widgets.Column(2, Widgets.Heading(Strings.MyWordsTitle), Widgets.Muted(Strings.MyWordsSubtitle));
		var add = Widgets.Button(Strings.CatalogAddWords, model.AddWords);
		add.VerticalAlignment = VerticalAlignment.Center;
		_filterRow.Children.Add(Widgets.Columns("*,Auto", 12, filters, add));
		ArrangeBody();
		var top = Widgets.Column(10, titles, _filterRow, _dates, _dateError, _filterHint, _chips);
		var page = Widgets.Rows("Auto,*", top, _body);
		page.RowSpacing = 12;
		page.Margin = new Thickness(28, 24);
		Content = new Panel { Children = { page, _overlay } };

		AddHandler(KeyDownEvent, OnShortcut);
	}

	protected override void Render(string? property)
	{
		var wordChanged = property is nameof(WordsViewModel.Selected) or nameof(WordsViewModel.Details) or nameof(WordsViewModel.Editing);
		if (wordChanged && IsVisible) _pronunciation?.Stop();
		_syncing = true;
		if (property is null or nameof(WordsViewModel.Items) or nameof(WordsViewModel.State))
		{
			List<int> decks = [0, .. _model.Decks.Select(deck => deck.Id)];
			_deck.ItemsSource = decks;
			_deck.SelectedItem = _model.DeckId ?? 0;
			List<string> languages = ["", .. _model.Languages];
			_language.ItemsSource = languages;
			_language.SelectedItem = _model.Language;
			ShowChips();
			ShowHeader();
		}

		if (property is null or nameof(WordsViewModel.DeckId))
			_deck.SelectedItem = _model.DeckId ?? 0;
		if (property is null or nameof(WordsViewModel.Language))
			_language.SelectedItem = _model.Language;
		if (property is null or nameof(WordsViewModel.DateFrom))
			_from.SelectedDate = _model.DateFrom;
		if (property is null or nameof(WordsViewModel.DateTo))
			_to.SelectedDate = _model.DateTo;
		if (_model is { DateFrom: null, DateTo: null } && _range.SelectedItem is not QuickDates.Custom)
			_range.SelectedItem = QuickDates.AnyTime;

		if (_shownItems != _model.Items)
			_list.ItemsSource = _shownItems = _model.Items;

		var selected = _model.Items.FirstOrDefault(word => word.Id == _model.Selected?.Id);
		if (!ReferenceEquals(_list.SelectedItem, selected))
		{
			_list.SelectedItem = selected;
			if (selected is not null)
				_list.ScrollIntoView(selected);
		}

		_syncing = false;

		_filterHint.Text = _model.FilterHint;
		_filterHint.IsVisible = _filterHint.Text.Length > 0;

		_dateError.Text = _model.DateError;
		_dateError.IsVisible = _model.DateError.Length > 0;
		var loading = _model.State == WordsState.Loading;
		_status.Text = _model.Failure.Length > 0
			? _model.Failure
			: loading
				? (_model.Items.Count == 0 ? Strings.MyWordsUpdating : Strings.MyWordsLoadingMore)
				: string.Format(Strings.WordsLoaded, _model.Items.Count, _model.TotalCount);
		_message.Text = _model.State switch
		{
			WordsState.Empty => Strings.MyWordsEmptyCollection,
			WordsState.NoMatches => Strings.MyWordsNoMatches,
			WordsState.Loading when _model.Items.Count == 0 => Strings.MyWordsUpdating,
			_ => "",
		};
		_message.IsVisible = _message.Text.Length > 0;
		_retry.IsVisible = _model.State == WordsState.Failed;
		_more.IsVisible = _model.HasMore && _model.State == WordsState.Ready;

		if (property is null or nameof(WordsViewModel.Details) or nameof(WordsViewModel.DetailsMessage) or nameof(WordsViewModel.DetailsCanRetry) or nameof(WordsViewModel.Selected))
			ShowDetails();
		if (_shownEditor != _model.Editing)
			ShowEditor();
		if (wordChanged && IsVisible) PreparePronunciation();
	}

	public async Task EnterAsync()
	{
		await _model.EnterAsync();
		PreparePronunciation();
	}

	private void PreparePronunciation()
	{
		if (_pronunciation is not null && _model.Editing is null && _model.Details is { } word && _model.Selected?.Id == word.Id)
			_ = _pronunciation.PrepareAsync(word.Id);
	}

	private static void Label(Control control, string name) => Avalonia.Automation.AutomationProperties.SetName(control, name);

	protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
	{
		base.OnAttachedToVisualTree(e);
		if (_pronunciation is not null) _pronunciation.Changed += PronunciationChanged;
		_audioClock.Start();
	}

	protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
	{
		if (_pronunciation is not null)
		{
			_pronunciation.Changed -= PronunciationChanged;
			_pronunciation.Stop();
		}
		_audioClock.Stop();
		base.OnDetachedFromVisualTree(e);
	}

	private void PronunciationChanged() => _pronunciationControls.ShowState(_pronunciation?.State ?? PronunciationPlayback.Unavailable);

	private static Control Row(WordDto word)
	{
		var night = Look.Current.IsDim;
		var ink = night ? Color.Parse("#dedede") : Color.Parse("#38271c");
		var muted = night ? Color.Parse("#bdbdbd") : Color.Parse("#705743");
		var paper = night ? Color.Parse("#393939") : Color.Parse("#f1e4c8");
		var title = Widgets.Text(word.Value, 15, ink, serif: true);
		title.FontWeight = FontWeight.SemiBold;
		var content = Widgets.Columns(Widths, 10,
			title,
			Widgets.Text(word.PrimaryTranslation, 15, ink),
			Widgets.Text(word.DictionaryName, 13, muted),
			Widgets.Text(LanguageChoice.NameOf(word.LanguageCode), 13, muted),
			Widgets.Text(word.DateAdded.ToLocalTime().ToString("d", System.Globalization.CultureInfo.CurrentCulture), 13, muted));
		var slip = new Border
		{
			Child = content,
			Background = Look.Brush(paper),
			BorderBrush = Look.Brush(Look.Current.Edge),
			BorderThickness = new Thickness(1),
			CornerRadius = new CornerRadius(5),
			Padding = new Thickness(10, 8),
			Margin = new Thickness(0, 2),
		};
		slip.AttachedToVisualTree += (_, _) =>
		{
			if (slip.FindAncestorOfType<ListBoxItem>() is not { } item)
				return;

			void Mark()
			{
				slip.BorderThickness = new Thickness(item.IsSelected ? 2 : 1);
				slip.BorderBrush = Look.Brush(item.IsSelected ? Look.Current.Accent : Look.Current.Edge);
				slip.Background = Look.Brush(item.IsSelected
					? (night ? Color.Parse("#555555") : Color.Parse("#e1c78d"))
					: paper);
			}

			item.PropertyChanged += (_, change) => { if (change.Property == ListBoxItem.IsSelectedProperty) Mark(); };
			Mark();
		};
		return slip;
	}

	private void ToggleDetails()
	{
		_showCompactDetails = !_showCompactDetails;
		ArrangeBody();
	}

	private void ArrangeBody()
	{
		var compact = Bounds.Width > 0 && Bounds.Width < 1050;
		var detailsWidth = Math.Min(650, 430 + Math.Max(0, Bounds.Width - 1360) * 0.32);
		_body.ColumnDefinitions = compact
			? ColumnDefinitions.Parse("*")
			: new ColumnDefinitions { new ColumnDefinition(GridLength.Star), new ColumnDefinition(new GridLength(detailsWidth)) };
		_filterRow.ColumnDefinitions = compact
			? ColumnDefinitions.Parse("*")
			: new ColumnDefinitions { new ColumnDefinition(GridLength.Star), new ColumnDefinition(new GridLength(detailsWidth)) };
		Grid.SetColumn(_tablePanel, 0);
		Grid.SetColumn(_detailsPanel, compact ? 0 : 1);
		_tablePanel.IsVisible = !compact || !_showCompactDetails;
		_detailsPanel.IsVisible = !compact || _showCompactDetails;
		_detailsToggle.IsVisible = compact;
		var label = _showCompactDetails ? Strings.WordsList : Strings.WordDetails;
		((TextBlock)_detailsToggle.Content!).Text = label;
		Label(_detailsToggle, label);
	}

	private void ShowHeader()
	{
		(WordSortBy Column, string Title)[] columns =
		[
			(WordSortBy.Value, Strings.WordColumn),
			(WordSortBy.Translation, Strings.TranslationHeading),
			(WordSortBy.DictionaryName, Strings.DeckLabel),
			(WordSortBy.Language, Strings.LanguageLabel),
			(WordSortBy.DateAdded, Strings.AddedColumn),
		];
		_header.Children.Clear();
		for (var i = 0; i < columns.Length; i++)
		{
			var (column, title) = columns[i];
			var mark = _model.SortBy != column ? "" : _model.SortDescending ? " ▾" : " ▴";
			var button = Widgets.Button(title + mark, () => _ = _model.SortAsync(column), ButtonKind.Quiet);
			button.HorizontalAlignment = HorizontalAlignment.Stretch;
			button.HorizontalContentAlignment = HorizontalAlignment.Left;
			button.Padding = new Thickness(0, 4);
			ToolTip.SetTip(button, $"{Strings.GridHint}\nCtrl+{i + 1}");
			Grid.SetColumn(button, i);
			_header.Children.Add(button);
		}
	}

	private void ShowChips()
	{
		_chips.Children.Clear();
		foreach (var (filter, text) in _model.Chips)
		{
			var chip = Widgets.Button($"{text}  ✕", () => _ = _model.RemoveFilterAsync(filter), ButtonKind.Secondary, string.Format(Strings.RemoveFilter, text));
			chip.MinHeight = 30;
			chip.Padding = new Thickness(12, 3);
			_chips.Children.Add(chip);
		}

		_chips.IsVisible = _chips.Children.Count > 0;
	}

	private void ShowDetails()
	{
		_details.Children.Clear();
		var back = _backs?.Of(_model.Selected?.DictionaryId) ?? CardBack.Classic;
		ShowCardFace(back);
		_details.Margin = new Thickness(back == CardBack.Paper ? 60 : 42);
		var (wordInk, translationInk, labelInk, _) = back switch
		{
			CardBack.Paper => Art.PaperWriting,
			CardBack.Sheets => Art.SheetWriting,
			_ => Art.WritingOf(FaceForSelected()),
		};
		TextBlock CardText(string text, double size, IBrush ink, bool serif = false)
		{
			var block = Widgets.Text(text, size, serif: serif, wrap: true);
			block.Foreground = ink;
			return block;
		}

		_details.Children.Add(CardText(Strings.WordDetails, 13, labelInk));
		if (_model.Details is not { } word)
		{
			_details.Children.Add(CardText(_model.DetailsMessage.Length > 0 ? _model.DetailsMessage : Strings.MyWordsSelectWord, 16, wordInk, true));
			if (_model.DetailsCanRetry)
				_details.Children.Add(Widgets.Button(Strings.Retry, () => _ = _model.SelectAsync(_model.Selected)));
			return;
		}

		_details.Children.Add(Marked(CardText(word.Value, 28, wordInk, true), _model.AppliedSearch));
		if (_pronunciation is not null)
		{
			_pronunciationControls.SetInk(wordInk);
			_pronunciationControls.ShowState(_pronunciation.State);
			_details.Children.Add(_pronunciationControls);
		}
		foreach (var group in word.Translations.GroupBy(entry => entry.Kind).OrderBy(group => group.Key))
		{
			_details.Children.Add(CardText(EntryRows.KindName(group.Key), 13, labelInk));
			foreach (var entry in group)
				_details.Children.Add(Marked(CardText(entry.Text, 16, translationInk), _model.AppliedSearch));
		}

		_details.Children.Add(CardText($"{word.DictionaryName} · {LanguageChoice.NameOf(word.LanguageCode)}", 13, labelInk));
		_details.Children.Add(CardText(string.Format(Strings.AddedOn, word.DateAdded.ToLocalTime()), 13, labelInk));
		_details.Children.Add(Widgets.Wrap(10,
			Widgets.Tip(Widgets.Button(Strings.EditWord, () => _ = _model.EditAsync(), ButtonKind.Primary), Strings.EditWordHint),
			Widgets.Tip(Widgets.Button(Strings.DeleteSelected, () => _ = _model.DeleteAsync()), Strings.DeleteSelectedHint)));
	}

	private void ShowCardFace(CardBack back)
	{
		_cardArt.Children.Clear();
		if (back == CardBack.Paper && _model.Selected is { } word)
		{
			var scrap = new PaperScrap { Width = CardControl.CardWidth, Height = CardControl.CardHeight, Texture = "paper-sheet" };
			scrap.Cut(PaperScrap.Outline(word.Id, mirrored: true));
			_cardArt.Children.Add(new Viewbox { Child = scrap, Stretch = Stretch.Fill });
			return;
		}

		var face = back == CardBack.Sheets
			? Art.Toned("card-face-typewriter")
			: FaceForSelected();
		_cardArt.Children.Add(new PaperCard { Face = face, PlainSheet = back == CardBack.Sheets });
	}

	private string FaceForSelected() => _settings is not null && _model.Selected is { } word ? Art.FaceOnTable(_settings.DeckFace(word.DictionaryId)) : _face;

	// Lays a marker over every occurrence of what was searched for.
	private static TextBlock Marked(TextBlock block, string search)
	{
		var text = block.Text ?? "";
		var at = search.Length == 0 ? -1 : text.IndexOf(search, StringComparison.CurrentCultureIgnoreCase);
		if (at < 0)
			return block;

		block.Text = null;
		var done = 0;
		while (at >= 0)
		{
			block.Inlines!.Add(new Run(text[done..at]));
			block.Inlines.Add(new Run(text.Substring(at, search.Length))
			{
				Background = Look.Brush(Look.Current.Accent),
				Foreground = Look.Brush(Look.Current.OnAccent),
			});
			done = at + search.Length;
			at = text.IndexOf(search, done, StringComparison.CurrentCultureIgnoreCase);
		}

		block.Inlines!.Add(new Run(text[done..]));
		return block;
	}

	private void ShowEditor()
	{
		_shownEditor = _model.Editing;
		_overlay.Children.Clear();
		if (_shownEditor is not { } draft)
			return;

		var value = Widgets.Input(draft, nameof(WordDraft.Value), Strings.WordHint, ValidationLimits.WordLength);
		var error = Widgets.Text("", 14, Look.Current.Danger, wrap: true);
		error.IsVisible = false;
		void ShowError(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
		{
			error.Text = _model.EditError;
			error.IsVisible = _model.EditError.Length > 0;
		}

		_model.PropertyChanged += ShowError;
		error.DetachedFromVisualTree += (_, _) => _model.PropertyChanged -= ShowError;

		var save = Widgets.Button(Strings.SaveWord, () => _ = _model.SaveEditAsync(), ButtonKind.Primary);
		var actions = Widgets.Row(10, Widgets.Button(Strings.Cancel, _model.CancelEdit), save);
		actions.HorizontalAlignment = HorizontalAlignment.Right;
		var body = Widgets.Column(12, Widgets.Field(Strings.WordLabel, value), Widgets.Muted(Strings.EntryHint, wrap: true), new EntryRows(draft));
		var content = Widgets.Column(16,
			Widgets.Heading(Strings.EditWord, 24),
			new ScrollViewer { Content = body, MaxHeight = 400, Padding = new Thickness(0, 0, 8, 0) },
			error,
			actions);
		_overlay.Children.Add(new Modal(content, 720, _model.CancelEdit, () => _ = _model.SaveEditAsync()));
	}

	private void OnScrolled(object? sender, ScrollChangedEventArgs e)
	{
		if (e.Source is ScrollViewer viewer && viewer.Offset.Y > 0 && viewer.Offset.Y >= viewer.Extent.Height - viewer.Viewport.Height - 120)
			_ = _model.LoadMoreAsync();
	}

	private void OnShortcut(object? sender, KeyEventArgs e)
	{
		if (_model.Editing is not null)
			return;

		if (e.KeyModifiers.HasFlag(KeyModifiers.Control) && e.Key is >= Key.D1 and <= Key.D5)
		{
			WordSortBy[] columns = [WordSortBy.Value, WordSortBy.Translation, WordSortBy.DictionaryName, WordSortBy.Language, WordSortBy.DateAdded];
			_ = _model.SortAsync(columns[e.Key - Key.D1]);
			e.Handled = true;
		}
		else if (_list.IsKeyboardFocusWithin && e.Key == Key.Enter)
		{
			_ = _model.EditAsync();
			e.Handled = true;
		}
		else if (_list.IsKeyboardFocusWithin && e.Key == Key.Delete)
		{
			_ = _model.DeleteAsync();
			e.Handled = true;
		}
	}
}
