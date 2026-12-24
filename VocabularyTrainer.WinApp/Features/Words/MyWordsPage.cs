using System.ComponentModel;
using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.WinApp.Features.Shell;
using VocabularyTrainer.WinApp.Preferences;
using VocabularyTrainer.WinApp.Shared;
using VocabularyTrainer.WinApp.Styling;

namespace VocabularyTrainer.WinApp.Features.Words
{
	internal sealed class MyWordsPage : PageControl, IMyWordsView
	{
		private static readonly Dictionary<string, WordSortBy> ColumnSorts = new()
		{
			["Value"] = WordSortBy.Value,
			["Translation"] = WordSortBy.Translation,
			["DictionaryName"] = WordSortBy.DictionaryName,
			["LanguageCode"] = WordSortBy.Language,
			["DateAdded"] = WordSortBy.DateAdded,
		};

		private readonly WordDeletionPreference _wordDeletionPreference;
		private readonly ComboBox MyWordsDictionaryCombo = new() { Name = nameof(MyWordsDictionaryCombo), DropDownStyle = ComboBoxStyle.DropDownList };
		private readonly ComboBox MyWordsLanguageCombo = new() { Name = nameof(MyWordsLanguageCombo), DropDownStyle = ComboBoxStyle.DropDownList };
		private readonly TextBox MyWordsSearchBox = new() { Name = nameof(MyWordsSearchBox), PlaceholderText = Constants.SearchWords };
		private readonly Button MyWordsApplyButton = new DarkButton { Name = nameof(MyWordsApplyButton), Text = Constants.Search };
		private readonly Label MyWordsFromLabel = new() { Name = nameof(MyWordsFromLabel), Text = Constants.From };
		private readonly DateTimePicker MyWordsDateFromPicker = new DarkDateTimePicker { Name = nameof(MyWordsDateFromPicker), ShowCheckBox = true, Checked = false };
		private readonly Label MyWordsToLabel = new() { Name = nameof(MyWordsToLabel), Text = Constants.To };
		private readonly DateTimePicker MyWordsDateToPicker = new DarkDateTimePicker { Name = nameof(MyWordsDateToPicker), ShowCheckBox = true, Checked = false };
		private readonly DataGridView MyWordsGrid = new() { Name = nameof(MyWordsGrid), AllowUserToOrderColumns = true, AllowUserToResizeRows = false };
		private readonly Label MyWordsPageLabel = new() { Name = nameof(MyWordsPageLabel), AutoEllipsis = true, TextAlign = ContentAlignment.MiddleCenter };
		private readonly Button MyWordsDeleteButton = new DarkButton { Name = nameof(MyWordsDeleteButton), Text = Constants.DeleteSelected, Enabled = false };
		private readonly Button MyWordsResetButton = new DarkButton { Name = nameof(MyWordsResetButton), Text = Constants.Reset };

		public MyWordsPage(WordDeletionPreference wordDeletionPreference)
		{
			_wordDeletionPreference = wordDeletionPreference;
			MyWordsApplyButton.Click += (_, _) => ApplyWordFilterRequested?.Invoke(this, EventArgs.Empty);
			MyWordsResetButton.Click += (_, _) => ResetWordFilterRequested?.Invoke(this, EventArgs.Empty);
			MyWordsDeleteButton.Click += MyWordsDeleteButton_Click;
			InitializeMyWordsGrid();

			_toolTip.SetToolTip(MyWordsDictionaryCombo, Constants.FilterDeckHint);
			_toolTip.SetToolTip(MyWordsLanguageCombo, Constants.FilterLanguageHint);
			_toolTip.SetToolTip(MyWordsSearchBox, Constants.SearchBoxHint);
			_toolTip.SetToolTip(MyWordsDateFromPicker, Constants.DateFromHint);
			_toolTip.SetToolTip(MyWordsDateToPicker, Constants.DateToHint);
			_toolTip.SetToolTip(_myWordsQuickDates, Constants.QuickDatesHint);
			_toolTip.SetToolTip(MyWordsApplyButton, Constants.ApplyFiltersHint);
			_toolTip.SetToolTip(MyWordsResetButton, Constants.ResetHint);
			_toolTip.SetToolTip(MyWordsGrid, Constants.GridHint);
			_toolTip.SetToolTip(_loadMoreWordsButton, Constants.LoadMoreHint);
			_toolTip.SetToolTip(MyWordsDeleteButton, Constants.DeleteSelectedHint);
		}

		// The Constants.AddWords shortcut.
		public event EventHandler? AddWordsRequested;

		public override IReadOnlyList<Button> PrimaryButtons => [MyWordsApplyButton];
		public override IReadOnlyList<Button> DangerButtons => [MyWordsDeleteButton];

		public override void ApplyStyles() => StyleMyWordsGrid();

		public override void OnPageActivated() => MyWordsPageEntered?.Invoke(this, EventArgs.Empty);

		public void LoadDictionaries(IReadOnlyList<DictionaryDto> dictionaries)
		{
			PopulateDictionaryFilter(dictionaries);
			PopulateLanguageFilter(dictionaries);
		}

		public event EventHandler? MyWordsPageEntered;

		public event EventHandler? ApplyWordFilterRequested;

		public event EventHandler? NextWordPageRequested;

		public event EventHandler? EditWordRequested;

		public event EventHandler? DeleteMyWordsWordRequested;

		public event EventHandler<WordSortBy>? MyWordsSortChanged;

		public event EventHandler? ResetWordFilterRequested;

		public event EventHandler? MyWordsSelectionChanged;

		public event EventHandler? MyWordsPageSizeChanged;

		public event EventHandler? RetryMyWordsRequested;

		public event EventHandler<WordFilter>? RemoveMyWordsFilterRequested;

		private readonly BindingList<WordDto> _currentMyWordsWords = [];

		private bool _myWordsLoadMoreQueued;

		private bool _updatingMyWordsRows;

		private int _myWordsTotalCount;

		private readonly System.Windows.Forms.Timer _myWordsLoadingTimer = new() { Interval = 240 };

		private string _myWordsLoadingText = string.Empty;

		private int _myWordsLoadingFrame;

		private string _myWordsSortColumn = "DateAdded";

		private bool _myWordsSortDesc = true;

		private Button _editWordButton;

		private readonly ComboBox _myWordsPageSize = new() { DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = Constants.WordsPerPage };

		private readonly ComboBox _myWordsQuickDates = new() { DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = Constants.QuickDateFilter };

		private readonly Button _loadMoreWordsButton = new DarkButton { Text = Constants.LoadMore, AccessibleName = Constants.LoadMoreWords, Visible = false };

		private bool _settingQuickDates;

		private readonly RichTextBox _myWordsDetails = new() { ReadOnly = true, BorderStyle = BorderStyle.None, DetectUrls = false, AccessibleName = Constants.SelectedWordDetails };

		private readonly FlowLayoutPanel _myWordsActiveFilters = new() { Dock = DockStyle.Fill, AutoScroll = true, WrapContents = false };

		private readonly Label _myWordsStatus = new() { Dock = DockStyle.Fill, AutoEllipsis = true, ForeColor = UiTheme.Muted, TextAlign = ContentAlignment.MiddleLeft, AccessibleName = Constants.WordsStatus };

		private readonly Label _myWordsFilterHint = new() { Dock = DockStyle.Fill, AutoEllipsis = true, ForeColor = UiTheme.Muted, TextAlign = ContentAlignment.MiddleLeft, AccessibleName = Constants.FilterStatus };

		private readonly Button _retryMyWords = new DarkButton { Text = Constants.Retry, Visible = false, AccessibleName = Constants.RetryLoadingWords };

		private readonly Button _retryWordDetails = new DarkButton { Text = Constants.RetryDetails, Visible = false };

		private readonly Button _openWordDetails = new DarkButton { Text = Constants.Details, Visible = false, Enabled = false, AccessibleName = Constants.ShowWordDetails };

		private Control _myWordsDetailsPanel;

		private Panel _myWordsDetailsHost;

		private bool _myWordsCompact;

		private bool _myWordsResultsFailed;

		private bool _myWordsResultsStale;

		private readonly Label _myWordsDateError = new() { Dock = DockStyle.Fill, ForeColor = UiTheme.Danger, AutoEllipsis = true, TextAlign = ContentAlignment.MiddleLeft, AccessibleName = Constants.DateFilterError };

		private Action<bool> _setMyWordsDatesExpanded;

		private Action _updateMyWordsAuxiliaryRows;

		private GetWordsPagedRequest _displayedMyWordsFilters = new();

		private bool _loadingMyWords;

		private bool _myWordsHasNext;

		public void BuildLayout()
		{
			var page = PageLayout(Constants.MyWordsTitle);
			var originalTitle = page.GetControlFromPosition(0, 0);
			page.Controls.Remove(originalTitle);
			originalTitle.Dispose();
			page.RowStyles[0].Height = 75;
			var heading = Stack(new RowStyle(SizeType.Absolute, 37), new RowStyle(SizeType.Percent, 100));
			var title = new Label { Text = Constants.MyWordsTitle, Font = UiTheme.Heading, ForeColor = UiTheme.Ink, TextAlign = ContentAlignment.MiddleLeft };
			var subtitle = new Label { Text = Constants.MyWordsSubtitle, Font = UiTheme.Small, ForeColor = UiTheme.Muted, TextAlign = ContentAlignment.MiddleLeft };
			Put(heading, title, 0, 0);
			Put(heading, subtitle, 0, 1);
			Put(page, heading, 0, 0);
			var body = Stack(new RowStyle(SizeType.Absolute, 108), new RowStyle(SizeType.Absolute, 0), new RowStyle(SizeType.Absolute, 0), new RowStyle(SizeType.Absolute, 0), new RowStyle(SizeType.Percent, 100), new RowStyle(SizeType.Absolute, 54));
			_updateMyWordsAuxiliaryRows = () =>
			{
				var scale = DeviceDpi / 96f;
				body.RowStyles[1].Height = _myWordsActiveFilters.Controls.Count > 0 ? 38 * scale : 0;
				body.RowStyles[2].Height = !string.IsNullOrEmpty(_myWordsFilterHint.Text) ? 28 * scale : 0;
				body.RowStyles[3].Height = !string.IsNullOrEmpty(_myWordsStatus.Text) || _retryMyWords.Visible ? 32 * scale : 0;
			};
			var filters = Stack(new RowStyle(SizeType.Absolute, 48), new RowStyle(SizeType.Absolute, 48), new RowStyle(SizeType.Absolute, 0));
			filters.BackColor = UiTheme.Surface;
			filters.Padding = new Padding(12, 5, 12, 5);

			var search = Grid(4, 1);
			search.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 52));
			search.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 48));
			search.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 160));
			search.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130));
			search.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
			MyWordsDictionaryCombo.AccessibleName = Constants.FilterByDeck;
			MyWordsLanguageCombo.AccessibleName = Constants.FilterByLanguage;
			MyWordsSearchBox.AccessibleName = Constants.SearchWordsAndTranslations;
			MyWordsDateFromPicker.AccessibleName = Constants.AddedFromDate;
			MyWordsDateToPicker.AccessibleName = Constants.AddedToDate;
			Put(search, MyWordsSearchBox, 0, 0, new Padding(0, 9, 10, 0));
			Put(search, MyWordsDictionaryCombo, 1, 0, new Padding(0, 9, 10, 0));
			Put(search, MyWordsLanguageCombo, 2, 0, new Padding(0, 9, 10, 0));
			Put(search, MyWordsApplyButton, 3, 0, new Padding(0, 4, 0, 4));

			var dates = Grid(5, 1);
			dates.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
			dates.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 126));
			dates.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
			dates.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 126));
			dates.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
			dates.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
			FieldLabel(MyWordsFromLabel);
			FieldLabel(MyWordsToLabel);
			Put(dates, MyWordsFromLabel, 0, 0, new Padding(0, 0, 8, 0));
			Put(dates, MyWordsDateFromPicker, 1, 0, new Padding(0, 10, 8, 0));
			Put(dates, MyWordsToLabel, 2, 0, new Padding(8, 0, 8, 0));
			Put(dates, MyWordsDateToPicker, 3, 0, new Padding(0, 10, 0, 0));
			Put(dates, _myWordsDateError, 4, 0, new Padding(8, 0, 0, 0));
			var filterActions = Grid(5, 1);
			filterActions.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 120));
			filterActions.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 150));
			filterActions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
			filterActions.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 170));
			filterActions.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130));
			filterActions.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
			var toggleDates = new DarkButton { Text = Constants.FiltersCollapsed, AccessibleName = Constants.ShowDateFilters, AccessibleDescription = Constants.DateFiltersCollapsed };
			var addWords = new DarkButton { Text = Constants.AddWords };
			addWords.Click += (_, _) => AddWordsRequested?.Invoke(this, EventArgs.Empty);
			_setMyWordsDatesExpanded = expanded =>
			{
				var scale = DeviceDpi / 96f;
				filters.RowStyles[2].Height = expanded ? 48 * scale : 0;
				body.RowStyles[0].Height = (expanded ? 156 : 108) * scale;
				toggleDates.Text = expanded ? Constants.FiltersExpanded : Constants.FiltersCollapsed;
				toggleDates.AccessibleName = expanded ? Constants.HideDateFilters : Constants.ShowDateFilters;
				toggleDates.AccessibleDescription = expanded ? Constants.DateFiltersExpanded : Constants.DateFiltersCollapsed;
				dates.Visible = expanded;
			};
			toggleDates.Click += (_, _) => _setMyWordsDatesExpanded(filters.RowStyles[2].Height == 0);
			Put(filterActions, toggleDates, 0, 0, new Padding(0, 4, 8, 4));
			Put(filterActions, _myWordsQuickDates, 1, 0, new Padding(0, 9, 8, 0));
			Put(filterActions, addWords, 3, 0, new Padding(0, 4, 8, 4));
			Put(filterActions, MyWordsResetButton, 4, 0, new Padding(0, 4, 0, 4));
			Put(filters, search, 0, 0);
			Put(filters, filterActions, 0, 1);
			Put(filters, dates, 0, 2);
			dates.Visible = false;

			var footer = Grid(3, 1);
			footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
			footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 120));
			footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 90));
			footer.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
			MyWordsPageLabel.TextAlign = ContentAlignment.MiddleLeft;
			Put(footer, MyWordsPageLabel, 0, 0, new Padding(4, 7, 4, 5));
			Put(footer, _loadMoreWordsButton, 1, 0, new Padding(8, 8, 0, 5));
			Put(footer, _openWordDetails, 2, 0, new Padding(8, 8, 0, 5));

			var details = Stack(new RowStyle(SizeType.Absolute, 38), new RowStyle(SizeType.Percent, 100), new RowStyle(SizeType.Absolute, 50));
			details.BackColor = UiTheme.Surface;
			details.Padding = new Padding(14);
			var detailsTitle = new Label { Text = Constants.WordDetails, Font = UiTheme.Section, ForeColor = UiTheme.Ink, Dock = DockStyle.Fill };
			var detailsHeader = Grid(2, 1);
			detailsHeader.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
			detailsHeader.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 120));
			detailsHeader.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
			Put(detailsHeader, detailsTitle, 0, 0);
			Put(detailsHeader, _retryWordDetails, 1, 0);
			var detailActions = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false };
			_editWordButton.Size = new Size(90, 38);
			MyWordsDeleteButton.Size = new Size(122, 38);
			detailActions.Controls.AddRange([_editWordButton, MyWordsDeleteButton]);
			Put(details, detailsHeader, 0, 0);
			Put(details, _myWordsDetails, 0, 1);
			Put(details, detailActions, 0, 2);

			_myWordsDetailsPanel = details;
			var content = Grid(2, 1);
			content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
			content.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 280));
			content.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
			_myWordsDetailsHost = new Panel { Dock = DockStyle.Fill };
			_myWordsDetailsHost.Controls.Add(details);
			Put(content, MyWordsGrid, 0, 0);
			Put(content, _myWordsDetailsHost, 1, 0, new Padding(8, 0, 0, 0));
			content.SizeChanged += (_, _) => AdjustWordsLayout(content);
			var status = Grid(2, 1);
			status.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
			status.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 90));
			status.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
			Put(status, _myWordsStatus, 0, 0);
			Put(status, _retryMyWords, 1, 0);
			Put(body, filters, 0, 0);
			Put(body, _myWordsActiveFilters, 0, 1);
			Put(body, _myWordsFilterHint, 0, 2);
			Put(body, status, 0, 3);
			Put(body, content, 0, 4, new Padding(0, 4, 0, 0));
			Put(body, footer, 0, 5);
			Put(page, body, 0, 1);
		}

		private void AdjustWordsLayout(TableLayoutPanel content)
		{
			var compact = content.Width * 96 / Math.Max(1, content.DeviceDpi) < 800;
			if (_myWordsCompact == compact) return;

			_myWordsCompact = compact;
			_openWordDetails.Visible = compact;
			_myWordsDetailsHost.Visible = !compact;
			content.ColumnStyles[1].Width = compact ? 0 : 280 * content.DeviceDpi / 96f;
		}

		public int MyWordsPageSize => _myWordsPageSize.SelectedItem is int size ? size : Constants.MyWordsPageSize;

		public int MyWordsFirstVisibleRow => Math.Max(0, MyWordsGrid.FirstDisplayedScrollingRowIndex);

		public void ShowMyWordDetails(WordDto? word, string message, bool canRetry = false)
		{
			if (_myWordsResultsStale) return;

			_retryWordDetails.Visible = word is null && canRetry;
			if (word is null)
			{
				_myWordsDetails.Text = message;
				return;
			}

			var entries = string.Join(Environment.NewLine, word.Translations.Select(entry => $"{TranslationKindNames.Of(entry.Kind)}: {entry.Text}"));
			_myWordsDetails.Text = string.Format(Constants.WordDetailsText, word.Value, entries, word.DictionaryName, FormatLanguageName(word.LanguageCode), word.DateAdded);
			HighlightMyWordsMatches(_displayedMyWordsFilters.Search);
		}

		private void HighlightMyWordsMatches(string? search)
		{
			if (string.IsNullOrWhiteSpace(search)) return;

			var text = _myWordsDetails.Text;
			var index = 0;
			while ((index = text.IndexOf(search, index, StringComparison.CurrentCultureIgnoreCase)) >= 0)
			{
				_myWordsDetails.Select(index, search.Length);
				_myWordsDetails.SelectionBackColor = UiTheme.Selected;
				_myWordsDetails.SelectionColor = UiTheme.Ink;
				index += search.Length;
			}

			_myWordsDetails.Select(0, 0);
			_myWordsDetails.ScrollToCaret();
		}

		private static string FormatLanguageName(string code)
		{
			try
			{
				return $"{System.Globalization.CultureInfo.GetCultureInfo(code).DisplayName} ({code})";
			}
			catch (System.Globalization.CultureNotFoundException)
			{
				return code;
			}
		}

		public void ShowMyWordsFilters(GetWordsPagedRequest filters)
		{
			_displayedMyWordsFilters = filters;
			while (_myWordsActiveFilters.Controls.Count > 0)
			{
				_myWordsActiveFilters.Controls[0].Dispose();
			}

			AddFilter(WordFilter.Search, filters.Search is null ? null : string.Format(Constants.SearchChip, filters.Search));
			var deck = MyWordsDictionaryCombo.Items.Cast<DictionaryComboItem>().FirstOrDefault(item => item.Id == filters.DictionaryId);
			AddFilter(WordFilter.Deck, filters.DictionaryId is null ? null : string.Format(Constants.TrainingHelpCurrentDeck, deck));
			AddFilter(WordFilter.Language, filters.Language is null ? null : string.Format(Constants.LanguageChip, filters.Language));
			AddFilter(WordFilter.From, filters.DateFrom is null ? null : string.Format(Constants.FromChip, filters.DateFrom));
			AddFilter(WordFilter.To, filters.DateTo is null ? null : string.Format(Constants.ToChip, filters.DateTo));
			UpdateMyWordsDraftIndicator();
			_updateMyWordsAuxiliaryRows?.Invoke();
		}

		private void AddFilter(WordFilter key, string? caption)
		{
			if (caption is null) return;

			var button = new WordFilterChip { Text = $"{caption}  ×", AutoSize = true, Height = 30, AccessibleName = string.Format(Constants.RemoveFilter, caption) };
			button.Click += (_, _) => RemoveMyWordsFilterRequested?.Invoke(this, key);
			_myWordsActiveFilters.Controls.Add(button);
		}

		public void ClearMyWordsFilter(WordFilter filter)
		{
			switch (filter)
			{
				case WordFilter.Search: MyWordsSearchBox.Clear(); break;
				case WordFilter.Deck: MyWordsDictionaryCombo.SelectedIndex = 0; break;
				case WordFilter.Language: MyWordsLanguageCombo.SelectedIndex = 0; break;
				case WordFilter.From: MyWordsDateFromPicker.Checked = false; break;
				case WordFilter.To: MyWordsDateToPicker.Checked = false; break;
			}
		}

		public void SetMyWordsLoading(bool loading)
		{
			_loadingMyWords = loading;
			MyWordsApplyButton.Enabled = MyWordsResetButton.Enabled = !loading;
			MyWordsSearchBox.Enabled = MyWordsDictionaryCombo.Enabled = MyWordsLanguageCombo.Enabled = !loading;
			_myWordsQuickDates.Enabled = !loading;
			MyWordsDateFromPicker.Enabled = MyWordsDateToPicker.Enabled = _myWordsPageSize.Enabled = !loading;
			MyWordsGrid.Enabled = !loading;
			_editWordButton.Enabled = MyWordsDeleteButton.Enabled = !loading && !_myWordsResultsStale && SelectedMyWordsWord is not null;
			_myWordsActiveFilters.Enabled = !loading && !_myWordsResultsFailed;
			_openWordDetails.Enabled = !loading && !_myWordsResultsStale && SelectedMyWordsWord is not null;
			_retryMyWords.Enabled = !loading;
			_loadMoreWordsButton.Enabled = !loading && _myWordsHasNext && !_myWordsResultsFailed;
			if (loading)
			{
				_myWordsLoadingFrame = 0;
				_myWordsLoadingTimer.Start();
			}
			else
			{
				_myWordsLoadingTimer.Stop();
				QueueMoreMyWordsIfNeeded();
			}
		}

		public void ShowMyWordsStatus(string message, bool retry, bool stale = false)
		{
			_myWordsResultsFailed = retry;
			_myWordsResultsStale = stale;
			_myWordsStatus.Text = message;
			_myWordsStatus.ForeColor = retry
				? UiTheme.Danger
				: UiTheme.Muted;
			_toolTip.SetToolTip(_myWordsStatus, message);
			if (stale)
			{
				_editWordButton.Enabled = MyWordsDeleteButton.Enabled = _openWordDetails.Enabled = false;
				_retryWordDetails.Visible = false;
				_myWordsDetails.Text = Constants.MyWordsStaleResults;
			}
			if (_loadingMyWords && !retry) _myWordsLoadingText = message.TrimEnd('…', '.');
			_retryMyWords.Visible = retry;
			_updateMyWordsAuxiliaryRows?.Invoke();
		}

		private void QueueMoreMyWordsIfNeeded()
		{
			if (_loadingMyWords || _myWordsResultsFailed || !_myWordsHasNext || _myWordsLoadMoreQueued) return;
			if (!MyWordsGrid.Visible || !IsHandleCreated || MyWordsGrid.RowCount == 0) return;

			var first = MyWordsGrid.FirstDisplayedScrollingRowIndex;
			var visible = MyWordsGrid.DisplayedRowCount(false);
			if (first < 0 || visible < 1 || first + visible < MyWordsGrid.RowCount - 3) return;

			_myWordsLoadMoreQueued = true;
			BeginInvoke(new Action(() =>
			{
				_myWordsLoadMoreQueued = false;
				if (!_loadingMyWords && !_myWordsResultsFailed && _myWordsHasNext && MyWordsGrid.Visible)
				{
					NextWordPageRequested?.Invoke(this, EventArgs.Empty);
				}
			}));
		}

		public void ShowMyWordsDateError(string message)
		{
			_myWordsDateError.Text = message;
			_setMyWordsDatesExpanded(true);
		}

		private void ShowCompactWordDetails(object? sender, EventArgs e)
		{
			if (SelectedMyWordsWord is null) return;

			using var dialog = new Form
			{
				Text = Constants.WordDetails,
				StartPosition = FormStartPosition.CenterParent,
				Size = new Size(480, 440),
				MinimumSize = new Size(340, 300),
				ShowInTaskbar = false,
				BackColor = UiTheme.Canvas,
				ForeColor = UiTheme.Ink
			};

			dialog.Controls.Add(_myWordsDetailsPanel);
			try
			{
				dialog.ShowDialog(FindForm());
			}
			finally
			{
				dialog.Controls.Remove(_myWordsDetailsPanel);
				_myWordsDetailsHost.Controls.Add(_myWordsDetailsPanel);
				_openWordDetails.Focus();
			}
		}

		private void UpdateMyWordsDraftIndicator()
		{
			_myWordsDateError.Text = string.Empty;
			var changed = MyWordsDictionaryId != _displayedMyWordsFilters.DictionaryId || MyWordsLanguage != _displayedMyWordsFilters.Language
				|| MyWordsSearch != _displayedMyWordsFilters.Search || MyWordsDateFrom != _displayedMyWordsFilters.DateFrom
				|| MyWordsDateTo != _displayedMyWordsFilters.DateTo;
			MyWordsApplyButton.Text = Constants.MyWordsApplyFilters;
			_myWordsFilterHint.Text = changed
				? Constants.MyWordsDraftFilters
				: _displayedMyWordsFilters.Search is not null && _myWordsTotalCount > 0
					? Constants.MyWordsSearchHint
					: string.Empty;
			_toolTip.SetToolTip(_myWordsFilterHint, _myWordsFilterHint.Text);
			_updateMyWordsAuxiliaryRows?.Invoke();
			MyWordsApplyButton.AccessibleDescription = changed ? Constants.FiltersChangedDescription : Constants.ApplyFiltersDescription;
		}

		public int? MyWordsDictionaryId
		{
			get
			{
				return MyWordsDictionaryCombo.SelectedItem is DictionaryComboItem item && item.Id.HasValue
					? item.Id
					: null;
			}
		}

		public string MyWordsLanguage
		{
			get
			{
				return MyWordsLanguageCombo.SelectedItem is string code && code != string.Empty
					? code
					: null;
			}
		}

		public string MyWordsSearch
		{
			get
			{
				return string.IsNullOrWhiteSpace(MyWordsSearchBox.Text)
					? null
					: MyWordsSearchBox.Text.Trim();
			}
		}

		public DateTime? MyWordsDateFrom
		{
			get
			{
				return MyWordsDateFromPicker.Checked
					? MyWordsDateFromPicker.Value.Date
					: null;
			}
		}

		public DateTime? MyWordsDateTo
		{
			get
			{
				return MyWordsDateToPicker.Checked
					? MyWordsDateToPicker.Value.Date.AddDays(1).AddTicks(-1)
					: null;
			}
		}

		public WordDto? SelectedMyWordsWord
		{
			get
			{
				if (MyWordsGrid.SelectedRows.Count == 0)
				{
					return null;
				}

				var index = MyWordsGrid.SelectedRows[0].Index;

				if (index < 0 || index >= _currentMyWordsWords.Count)
				{
					return null;
				}

				return _currentMyWordsWords[index];
			}
		}

		public void LoadMyWordsPage(PagedResult<WordDto> result, bool append = false)
		{
			_updatingMyWordsRows = true;
			try
			{
				if (!append)
				{
					_currentMyWordsWords.Clear();
					MyWordsGrid.ClearSelection();
				}

				var existingIds = _currentMyWordsWords.Select(word => word.Id).ToHashSet();
				foreach (var word in result.Items)
				{
					if (existingIds.Add(word.Id)) _currentMyWordsWords.Add(word);
				}

				if (!append) MyWordsGrid.ClearSelection();
			}
			finally
			{
				_updatingMyWordsRows = false;
			}

			if (!append) MyWordsSelectionChanged?.Invoke(this, EventArgs.Empty);

			UpdateSortGlyph();

			_myWordsTotalCount = result.TotalCount;
			MyWordsPageLabel.Text = result.TotalCount == 0
				? Constants.MyWordsNoResults
				: string.Format(Constants.WordsLoaded, _currentMyWordsWords.Count, _myWordsTotalCount);
			_myWordsHasNext = result.HasNextPage;
			_loadMoreWordsButton.Visible = _myWordsHasNext;
			_loadMoreWordsButton.Enabled = !_loadingMyWords && _myWordsHasNext;
		}

		public bool SelectMyWord(int wordId, int firstVisibleRow)
		{
			var index = _currentMyWordsWords.ToList().FindIndex(word => word.Id == wordId);
			if (index < 0 || index >= MyWordsGrid.Rows.Count)
			{
				if (MyWordsGrid.Rows.Count > 0) MyWordsGrid.FirstDisplayedScrollingRowIndex = Math.Clamp(firstVisibleRow, 0, MyWordsGrid.Rows.Count - 1);
				return false;
			}

			MyWordsGrid.Rows[index].Selected = true;
			MyWordsGrid.CurrentCell = MyWordsGrid.Rows[index].Cells[0];
			var first = Math.Clamp(firstVisibleRow, 0, MyWordsGrid.Rows.Count - 1);
			var visible = Math.Max(1, MyWordsGrid.DisplayedRowCount(false));
			if (index < first || index >= first + visible) first = index;

			MyWordsGrid.FirstDisplayedScrollingRowIndex = first;
			return true;
		}

		private void InitializeMyWordsGrid()
		{
			MyWordsDateFromPicker.Format = DateTimePickerFormat.Custom;
			MyWordsDateToPicker.Format = DateTimePickerFormat.Custom;

			MyWordsDateFromPicker.CustomFormat = MyWordsDateToPicker.CustomFormat = "dd.MM.yy";

			MyWordsPageLabel.Font = UiTheme.Small;
			MyWordsSearchBox.KeyDown += OnSearchKeyDown;
			_myWordsPageSize.Items.AddRange([10, 25, 50]);
			_myWordsPageSize.SelectedIndex = 0;
			_myWordsPageSize.SelectedIndexChanged += (_, _) => MyWordsPageSizeChanged?.Invoke(this, EventArgs.Empty);
			_myWordsQuickDates.Items.AddRange([Constants.AnyTime, Constants.Today, Constants.Last7Days, Constants.Last30Days, Constants.CustomDates]);
			_myWordsQuickDates.SelectedIndex = 0;
			_myWordsQuickDates.SelectedIndexChanged += OnMyWordsQuickDatesChanged;
			_loadMoreWordsButton.Click += (_, _) => NextWordPageRequested?.Invoke(this, EventArgs.Empty);
			_myWordsDetails.BackColor = UiTheme.Surface;
			_myWordsDetails.ForeColor = UiTheme.Ink;
			_myWordsDetails.Font = UiTheme.Body;
			_myWordsDetails.Text = Constants.MyWordsSelectWord;
			_myWordsLoadingTimer.Tick += (_, _) =>
			{
				_myWordsLoadingFrame = (_myWordsLoadingFrame + 1) % 4;
				_myWordsStatus.Text = _myWordsLoadingText + new string('.', _myWordsLoadingFrame);
			};
			Disposed += (_, _) => _myWordsLoadingTimer.Dispose();
			_retryMyWords.Click += (_, _) => RetryMyWordsRequested?.Invoke(this, EventArgs.Empty);
			_retryWordDetails.Click += (_, _) => MyWordsSelectionChanged?.Invoke(this, EventArgs.Empty);
			_openWordDetails.Click += ShowCompactWordDetails;
			MyWordsSearchBox.TextChanged += (_, _) => UpdateMyWordsDraftIndicator();
			MyWordsDictionaryCombo.SelectedIndexChanged += (_, _) => UpdateMyWordsDraftIndicator();
			MyWordsLanguageCombo.SelectedIndexChanged += (_, _) => UpdateMyWordsDraftIndicator();
			MyWordsDateFromPicker.ValueChanged += OnMyWordsDateChanged;
			MyWordsDateToPicker.ValueChanged += OnMyWordsDateChanged;
			MyWordsLanguageCombo.FormattingEnabled = true;
			MyWordsLanguageCombo.Format += FormatLanguageFilter;

			MyWordsGrid.AutoGenerateColumns = false;
			MyWordsGrid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
			MyWordsGrid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
			MyWordsGrid.MultiSelect = false;
			MyWordsGrid.ReadOnly = true;
			MyWordsGrid.DataSource = _currentMyWordsWords;
			MyWordsGrid.AllowUserToAddRows = false;
			MyWordsGrid.AllowUserToDeleteRows = false;
			MyWordsGrid.RowHeadersVisible = false;
			MyWordsGrid.Font = UiTheme.Small;
			MyWordsGrid.ColumnHeadersDefaultCellStyle.Font = UiTheme.Body;
			MyWordsGrid.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.None;
			MyWordsGrid.RowTemplate.Height = 48;
			MyWordsGrid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;

			MyWordsGrid.Columns.AddRange(
				new DataGridViewTextBoxColumn { Name = "Value", DataPropertyName = "Value", HeaderText = Constants.WordColumn, FillWeight = 25, SortMode = DataGridViewColumnSortMode.Programmatic },
				new DataGridViewTextBoxColumn { Name = "Translation", DataPropertyName = "PrimaryTranslation", HeaderText = Constants.TranslationHeading, FillWeight = 28, SortMode = DataGridViewColumnSortMode.Programmatic },
				new DataGridViewTextBoxColumn { Name = "DictionaryName", DataPropertyName = "DictionaryName", HeaderText = Constants.DeckLabel, FillWeight = 19, SortMode = DataGridViewColumnSortMode.Programmatic },
				new DataGridViewTextBoxColumn { Name = "LanguageCode", DataPropertyName = "LanguageCode", HeaderText = Constants.LanguageLabel, FillWeight = 14, MinimumWidth = 82, SortMode = DataGridViewColumnSortMode.Programmatic },
				new DataGridViewTextBoxColumn
				{
					Name = "DateAdded",
					DataPropertyName = "DateAdded",
					HeaderText = Constants.AddedColumn,
					FillWeight = 14,
					MinimumWidth = 78,
					SortMode = DataGridViewColumnSortMode.Programmatic,
					DefaultCellStyle = { Format = "dd/MM/yy" }
				}
			);

			MyWordsGrid.ColumnHeaderMouseClick += MyWordsGrid_ColumnHeaderMouseClick;
			MyWordsGrid.CellToolTipTextNeeded += OnMyWordsCellToolTipTextNeeded;
			MyWordsGrid.Scroll += (_, _) => QueueMoreMyWordsIfNeeded();
			MyWordsGrid.CellDoubleClick += OnWordDoubleClick;
			MyWordsGrid.AccessibleName = Constants.WordsList;
			MyWordsGrid.AccessibleDescription = Constants.GridKeyboardHint;
			MyWordsGrid.KeyDown += OnMyWordsGridKeyDown;

			_editWordButton = new DarkButton
			{
				Text = Constants.EditWord,
				Enabled = false
			};

			_editWordButton.Click += (_, _) => EditWordRequested?.Invoke(this, EventArgs.Empty);
			_toolTip.SetToolTip(_editWordButton, Constants.EditWordHint);

			MyWordsDeleteButton.Enabled = false;
			MyWordsGrid.SelectionChanged += UpdateActions;

			void UpdateActions(object? sender, EventArgs args)
			{
				if (_updatingMyWordsRows) return;

				_editWordButton.Enabled = MyWordsDeleteButton.Enabled = !_loadingMyWords && !_myWordsResultsStale && SelectedMyWordsWord is not null;
				_openWordDetails.Enabled = !_loadingMyWords && !_myWordsResultsStale && SelectedMyWordsWord is not null;
				if (_myWordsResultsStale) return;
				MyWordsSelectionChanged?.Invoke(this, EventArgs.Empty);
				QueueMoreMyWordsIfNeeded();
			}
		}

		private void StyleMyWordsGrid()
		{
			MyWordsGrid.BackgroundColor = UiTheme.Canvas;
			MyWordsGrid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
			MyWordsGrid.DefaultCellStyle.Padding = new Padding(12, 4, 12, 4);
			MyWordsGrid.DefaultCellStyle.Font = UiTheme.Body;
			MyWordsGrid.DefaultCellStyle.SelectionBackColor = UiTheme.Selected;
			MyWordsGrid.AlternatingRowsDefaultCellStyle.BackColor = UiTheme.Surface;
			MyWordsGrid.ColumnHeadersDefaultCellStyle.Font = UiTheme.Small;
			MyWordsGrid.ColumnHeadersDefaultCellStyle.ForeColor = UiTheme.Muted;
			MyWordsGrid.Columns["Value"].DefaultCellStyle.Font = UiTheme.Section;
			MyWordsGrid.Columns["LanguageCode"].DefaultCellStyle.Padding = new Padding(3, 4, 3, 4);
			MyWordsGrid.Columns["DateAdded"].DefaultCellStyle.Padding = new Padding(3, 4, 3, 4);
		}

		private void OnMyWordsCellToolTipTextNeeded(object? sender, DataGridViewCellToolTipTextNeededEventArgs e)
		{
			if (e.RowIndex < 0 || e.RowIndex >= _currentMyWordsWords.Count || e.ColumnIndex < 0) return;

			var word = _currentMyWordsWords[e.RowIndex];
			var column = MyWordsGrid.Columns[e.ColumnIndex].Name;
			e.ToolTipText = column switch
			{
				"Value" => word.Value,
				"Translation" => word.PrimaryTranslation,
				"DictionaryName" => word.DictionaryName,
				"LanguageCode" => FormatLanguageName(word.LanguageCode),
				"DateAdded" => word.DateAdded.ToString("d"),
				_ => string.Empty
			};
		}

		private void OnMyWordsQuickDatesChanged(object? sender, EventArgs e)
		{
			if (_settingQuickDates) return;
			if (_myWordsQuickDates.SelectedIndex == 4)
			{
				_setMyWordsDatesExpanded?.Invoke(true);
				if (IsHandleCreated) BeginInvoke(new Action(FocusMyWordsFromDate));
				return;
			}

			_settingQuickDates = true;
			try
			{
				var days = _myWordsQuickDates.SelectedIndex switch { 1 => 1, 2 => 7, 3 => 30, _ => 0 };
				MyWordsDateFromPicker.Checked = days > 0;
				MyWordsDateToPicker.Checked = days > 0;
				if (days > 0)
				{
					MyWordsDateFromPicker.Value = DateTime.Today.AddDays(1 - days);
					MyWordsDateToPicker.Value = DateTime.Today;
				}
			}
			finally
			{
				_settingQuickDates = false;
			}

			UpdateMyWordsDraftIndicator();
		}

		private void FocusMyWordsFromDate()
		{
			if (!IsDisposed && MyWordsDateFromPicker.Visible) MyWordsDateFromPicker.Focus();
		}

		private void OnMyWordsDateChanged(object? sender, EventArgs e)
		{
			if (!_settingQuickDates)
			{
				_settingQuickDates = true;
				try
				{
					_myWordsQuickDates.SelectedIndex = 4;
				}
				finally
				{
					_settingQuickDates = false;
				}
			}
			UpdateMyWordsDraftIndicator();
		}

		private void OnSearchKeyDown(object? sender, KeyEventArgs args)
		{
			if (args.KeyCode != Keys.Enter) return;

			args.SuppressKeyPress = true;
			ApplyWordFilterRequested?.Invoke(this, EventArgs.Empty);
		}

		private static void FormatLanguageFilter(object sender, ListControlConvertEventArgs args)
		{
			if (args.ListItem is string code && code.Length == 0) args.Value = Constants.AllLanguages;
		}

		private void OnWordDoubleClick(object? sender, DataGridViewCellEventArgs args)
		{
			if (args.RowIndex < 0 || _myWordsResultsStale) return;

			EditWordRequested?.Invoke(this, EventArgs.Empty);
		}

		public UpdateWordRequest? EditWord(WordDto word)
		{
			using var dialog = new EditWordForm(word);

			return dialog.ShowDialog(MyWordsDialogOwner()) == DialogResult.OK
				? dialog.EditedWord
				: null;
		}

		private IWin32Window MyWordsDialogOwner()
		{
			return _myWordsDetailsPanel?.FindForm() ?? FindForm();
		}

		private void PopulateDictionaryFilter(IReadOnlyList<DictionaryDto> dictionaries)
		{
			var previousId = MyWordsDictionaryId;

			MyWordsDictionaryCombo.Items.Clear();
			MyWordsDictionaryCombo.Items.Add(new DictionaryComboItem(null, Constants.AllDecks));

			foreach (var dictionary in dictionaries)
			{
				MyWordsDictionaryCombo.Items.Add(new DictionaryComboItem(dictionary.Id, dictionary.ToString()));
			}

			var targetIndex = 0;

			if (previousId.HasValue)
			{
				for (int i = 1; i < MyWordsDictionaryCombo.Items.Count; i++)
				{
					if (MyWordsDictionaryCombo.Items[i] is DictionaryComboItem item && item.Id == previousId)
					{
						targetIndex = i;
						break;
					}
				}
			}

			MyWordsDictionaryCombo.SelectedIndex = targetIndex;
		}

		private void PopulateLanguageFilter(IReadOnlyList<DictionaryDto> dictionaries)
		{
			var previousCode = MyWordsLanguage;

			MyWordsLanguageCombo.Items.Clear();
			MyWordsLanguageCombo.Items.Add(string.Empty);

			var languageCodes = dictionaries
				.Where(d => !string.IsNullOrEmpty(d.LanguageCode))
				.Select(d => d.LanguageCode!)
				.Distinct()
				.OrderBy(c => c);

			foreach (var code in languageCodes)
			{
				MyWordsLanguageCombo.Items.Add(code);
			}

			var targetIndex = 0;

			if (previousCode != null)
			{
				for (int i = 1; i < MyWordsLanguageCombo.Items.Count; i++)
				{
					if ((string)MyWordsLanguageCombo.Items[i] == previousCode)
					{
						targetIndex = i;
						break;
					}
				}
			}

			MyWordsLanguageCombo.SelectedIndex = targetIndex;
		}

		public void ResetMyWordsFilters()
		{
			MyWordsDictionaryCombo.SelectedIndex = 0;
			MyWordsLanguageCombo.SelectedIndex = 0;
			MyWordsSearchBox.Clear();
			MyWordsDateFromPicker.Checked = false;
			MyWordsDateToPicker.Checked = false;
			_myWordsQuickDates.SelectedIndex = 0;
			_myWordsSortColumn = "DateAdded";
			_myWordsSortDesc = true;
		}

		private void MyWordsDeleteButton_Click(object sender, EventArgs e)
		{
			if (_myWordsResultsStale) return;
			if (MyWordsGrid.SelectedRows.Count == 0)
			{
				return;
			}

			var word = MyWordsGrid.SelectedRows[0].Cells["Value"].Value?.ToString() ?? string.Empty;

			if (ConfirmWordDeletion(word, MyWordsDialogOwner()))
			{
				DeleteMyWordsWordRequested?.Invoke(sender, e);
			}
		}

		private void MyWordsGrid_ColumnHeaderMouseClick(object? sender, DataGridViewCellMouseEventArgs e)
		{
			if (e.ColumnIndex < 0) return;

			ChangeMyWordsSort(MyWordsGrid.Columns[e.ColumnIndex].Name);
		}

		private void OnMyWordsGridKeyDown(object? sender, KeyEventArgs e)
		{
			if (!e.Control || e.KeyCode < Keys.D1 || e.KeyCode > Keys.D5) return;

			string[] columns = ["Value", "Translation", "DictionaryName", "LanguageCode", "DateAdded"];
			ChangeMyWordsSort(columns[e.KeyCode - Keys.D1]);
			e.SuppressKeyPress = true;
		}

		private void ChangeMyWordsSort(string col)
		{

			if (col == _myWordsSortColumn)
			{
				_myWordsSortDesc = !_myWordsSortDesc;
			}
			else
			{
				_myWordsSortColumn = col;
				_myWordsSortDesc = false;
			}

			MyWordsSortChanged?.Invoke(this, ColumnSorts[col]);
		}

		private void UpdateSortGlyph()
		{
			foreach (DataGridViewColumn col in MyWordsGrid.Columns)
			{
				col.HeaderCell.SortGlyphDirection = SortOrder.None;
			}

			if (MyWordsGrid.Columns.Contains(_myWordsSortColumn))
			{
				MyWordsGrid.Columns[_myWordsSortColumn].HeaderCell.SortGlyphDirection =
					_myWordsSortDesc
						? SortOrder.Descending
						: SortOrder.Ascending;
				MyWordsGrid.AccessibleDescription = string.Format(
					_myWordsSortDesc ? Constants.SortedDescending : Constants.SortedAscending,
					MyWordsGrid.Columns[_myWordsSortColumn].HeaderText);
			}
		}

		private bool ConfirmWordDeletion(string word, IWin32Window owner)
		{
			if (_wordDeletionPreference.SkipConfirmation) return true;

			using var dialog = new ConfirmationDialog(Constants.DeleteCardTitle, Constants.DeleteWordWarning, Constants.Delete, word);
			if (dialog.ShowDialog(owner) != DialogResult.OK) return false;

			if (dialog.SkipFutureConfirmations && !_wordDeletionPreference.SetSkip(true)) Messages.ShowError(Constants.PreferenceSaveFailed);
			return true;
		}

		private sealed class DictionaryComboItem(int? id, string display)
		{
			public int? Id => id;
			public override string ToString() => display;
		}
	}
}
