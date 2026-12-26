using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.VisualTree;
using Common;
using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.Desktop.Presentation;
using VocabularyTrainer.Desktop.Resources;
using VocabularyTrainer.Desktop.Styling;

namespace VocabularyTrainer.Desktop.Views;

/// <summary>Every word, with search, filters, sorting, details, editing and deleting.</summary>
internal sealed class WordsView : ScreenView
{
	private const string Widths = "3*,3*,2*,1.2*,1.2*";

	private readonly WordsViewModel _model;
	private readonly ListBox _list = new() { Background = null, SelectionMode = SelectionMode.Single };
	private readonly Grid _header = new() { ColumnDefinitions = ColumnDefinitions.Parse(Widths), Margin = new Thickness(12, 0, 24, 0) };
	private readonly WrapPanel _chips = new() { ItemSpacing = 8, LineSpacing = 8 };
	private readonly ComboBox _deck = new() { MinHeight = 38, Width = 180 };
	private readonly ComboBox _language = new() { MinHeight = 38, Width = 150 };
	private readonly ComboBox _range = new() { MinHeight = 38, Width = 150 };
	private readonly CalendarDatePicker _from = new() { Width = 170, MinHeight = 38 };
	private readonly CalendarDatePicker _to = new() { Width = 170, MinHeight = 38 };
	private readonly Control _dates;
	private readonly TextBlock _dateError = Ui.Text("", 14, Look.Current.Danger);
	private readonly TextBlock _status = Ui.Muted("");
	private readonly TextBlock _filterHint = Ui.Text("", 13, Look.Current.Accent, wrap: true);
	private readonly TextBlock _message = Ui.Text("", 18, serif: true, wrap: true);
	private readonly Button _retry;
	private readonly Button _more;
	private readonly StackPanel _details = new() { Spacing = 10 };
	private readonly Panel _overlay = new();
	private IReadOnlyList<WordDto>? _shownItems;
	private WordDraft? _shownEditor;
	private bool _syncing;

	public WordsView(WordsViewModel model)
	{
		_model = model;
		Watch(model);

		var search = Ui.Input(model, nameof(WordsViewModel.Search), Strings.SearchWords, ValidationLimits.TranslationLength);
		search.MinWidth = 240;
		search.KeyDown += (_, e) =>
		{
			if (e.Key == Key.Enter)
				_ = model.ApplyAsync();
		};

		_deck.ItemTemplate = new FuncDataTemplate<int>((id, _) => Ui.Text(id == 0 ? Strings.AllDecks : model.Decks.FirstOrDefault(deck => deck.Id == id)?.Name ?? ""));
		_deck.SelectionChanged += (_, _) => { if (!_syncing && _deck.SelectedItem is int id) model.DeckId = id == 0 ? null : id; };
		_language.ItemTemplate = new FuncDataTemplate<string>((code, _) => Ui.Text(string.IsNullOrEmpty(code) ? Strings.AllLanguages : LanguageChoice.NameOf(code)));
		_language.SelectionChanged += (_, _) => { if (!_syncing && _language.SelectedItem is string code) model.Language = code; };
		_range.ItemTemplate = new FuncDataTemplate<QuickDates>((range, _) => Ui.Text(range switch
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

		var apply = Ui.Tip(Ui.Button(Strings.Search, () => _ = model.ApplyAsync(), ButtonKind.Primary), Strings.ApplyFiltersHint);
		var reset = Ui.Tip(Ui.Button(Strings.Reset, () => _ = model.ResetAsync()), Strings.ResetHint);
		Ui.Tip(search, Strings.SearchBoxHint);
		Ui.Tip(_deck, Strings.FilterDeckHint);
		Ui.Tip(_language, Strings.FilterLanguageHint);
		Ui.Tip(_range, Strings.QuickDatesHint);
		Ui.Tip(_from, Strings.DateFromHint);
		Ui.Tip(_to, Strings.DateToHint);
		var filters = Ui.Wrap(10, search, _deck, _language, _range, apply, reset);
		_dates = Ui.Wrap(10, Ui.Row(8, Ui.Muted(Strings.From), _from), Ui.Row(8, Ui.Muted(Strings.To), _to));
		_dates.IsVisible = false;

		_list.ItemTemplate = new FuncDataTemplate<WordDto>((word, _) => word is null ? null : Row(word));
		_list.SelectionChanged += (_, _) =>
		{
			if (!_syncing && _list.SelectedItem is WordDto word && word.Id != model.Selected?.Id)
				_ = model.SelectAsync(word);
		};
		_list.DoubleTapped += (_, _) => _ = model.EditAsync();
		_list.AddHandler(ScrollViewer.ScrollChangedEvent, OnScrolled);
		Label(_list, Strings.WordsList);

		_retry = Ui.Button(Strings.Retry, () => _ = model.RetryAsync(), ButtonKind.Primary);
		_more = Ui.Tip(Ui.Button(Strings.LoadMore, () => _ = model.LoadMoreAsync()), Strings.LoadMoreHint);
		var footer = Ui.Columns("*,Auto,Auto", 10, _status, _retry, _more);
		_status.VerticalAlignment = VerticalAlignment.Center;
		_message.HorizontalAlignment = HorizontalAlignment.Center;
		_message.VerticalAlignment = VerticalAlignment.Center;
		_message.TextAlignment = Avalonia.Media.TextAlignment.Center;
		_message.Margin = new Thickness(30);

		var table = Ui.Rows("Auto,*,Auto", _header, new Panel { Children = { _list, _message } }, footer);
		table.RowSpacing = 8;
		var body = Ui.Columns("*,300", 16, Ui.Panel(table, 12), Ui.Panel(new ScrollViewer { Content = _details }, 18));

		var titles = Ui.Column(2, Ui.Heading(Strings.MyWordsTitle), Ui.Muted(Strings.MyWordsSubtitle));
		var add = Ui.Button(Strings.AddWords, model.AddWords);
		add.VerticalAlignment = VerticalAlignment.Center;
		var top = Ui.Column(10, Ui.Columns("*,Auto", 12, titles, add), filters, _dates, _dateError, _filterHint, _chips);
		var page = Ui.Rows("Auto,*", top, body);
		page.RowSpacing = 12;
		page.Margin = new Thickness(28, 24);
		Content = new Panel { Children = { page, _overlay } };

		AddHandler(KeyDownEvent, OnShortcut);
	}

	protected override void Render(string? property)
	{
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
	}

	private static void Label(Control control, string name) => Avalonia.Automation.AutomationProperties.SetName(control, name);

	private static Control Row(WordDto word) => Ui.Columns(Widths, 10,
		Ui.Text(word.Value, 15),
		Ui.Text(word.PrimaryTranslation, 15),
		Ui.Muted(word.DictionaryName),
		Ui.Muted(LanguageChoice.NameOf(word.LanguageCode)),
		Ui.Muted(word.DateAdded.ToLocalTime().ToString("d", System.Globalization.CultureInfo.CurrentCulture)));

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
			var button = Ui.Button(title + mark, () => _ = _model.SortAsync(column), ButtonKind.Quiet);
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
			var chip = Ui.Button($"{text}  ✕", () => _ = _model.RemoveFilterAsync(filter), ButtonKind.Secondary, string.Format(Strings.RemoveFilter, text));
			chip.MinHeight = 30;
			chip.Padding = new Thickness(12, 3);
			_chips.Children.Add(chip);
		}

		_chips.IsVisible = _chips.Children.Count > 0;
	}

	private void ShowDetails()
	{
		_details.Children.Clear();
		_details.Children.Add(Ui.Muted(Strings.WordDetails));
		if (_model.Details is not { } word)
		{
			_details.Children.Add(Ui.Text(_model.DetailsMessage.Length > 0 ? _model.DetailsMessage : Strings.MyWordsSelectWord, 15, wrap: true));
			if (_model.DetailsCanRetry)
				_details.Children.Add(Ui.Button(Strings.Retry, () => _ = _model.SelectAsync(_model.Selected)));
			return;
		}

		_details.Children.Add(Marked(Ui.Text(word.Value, 24, serif: true, wrap: true), _model.AppliedSearch));
		foreach (var group in word.Translations.GroupBy(entry => entry.Kind).OrderBy(group => group.Key))
		{
			_details.Children.Add(Ui.Muted(EntryRows.KindName(group.Key)));
			foreach (var entry in group)
				_details.Children.Add(Marked(Ui.Text(entry.Text, 15, wrap: true), _model.AppliedSearch));
		}

		_details.Children.Add(Ui.Muted($"{word.DictionaryName} · {LanguageChoice.NameOf(word.LanguageCode)}", wrap: true));
		_details.Children.Add(Ui.Muted(string.Format(Strings.AddedOn, word.DateAdded.ToLocalTime())));
		_details.Children.Add(Ui.Wrap(10,
			Ui.Tip(Ui.Button(Strings.EditWord, () => _ = _model.EditAsync(), ButtonKind.Primary), Strings.EditWordHint),
			Ui.Tip(Ui.Button(Strings.DeleteSelected, () => _ = _model.DeleteAsync(), ButtonKind.Danger), Strings.DeleteSelectedHint)));
	}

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

		var value = Ui.Input(draft, nameof(WordDraft.Value), Strings.WordHint, ValidationLimits.WordLength);
		var error = Ui.Text("", 14, Look.Current.Danger, wrap: true);
		error.IsVisible = false;
		void ShowError(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
		{
			error.Text = _model.EditError;
			error.IsVisible = _model.EditError.Length > 0;
		}

		_model.PropertyChanged += ShowError;
		error.DetachedFromVisualTree += (_, _) => _model.PropertyChanged -= ShowError;

		var save = Ui.Button(Strings.SaveWord, () => _ = _model.SaveEditAsync(), ButtonKind.Primary);
		var actions = Ui.Row(10, Ui.Button(Strings.Cancel, _model.CancelEdit), save);
		actions.HorizontalAlignment = HorizontalAlignment.Right;
		var body = Ui.Column(12, Ui.Field(Strings.WordLabel, value), Ui.Muted(Strings.EntryHint, wrap: true), new EntryRows(draft));
		var content = Ui.Column(16,
			Ui.Heading(Strings.EditWord, 24),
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
