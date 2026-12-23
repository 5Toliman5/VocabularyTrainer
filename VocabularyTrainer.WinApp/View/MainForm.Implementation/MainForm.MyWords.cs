using VocabularyTrainer.Client.Core.Models;
using System.ComponentModel;
using VocabularyTrainer.WinApp.Infrastructure;
using VocabularyTrainer.WinApp.View;

namespace VocabularyTrainer.WinApp
{
	public partial class MainForm
	{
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
		private readonly ComboBox _myWordsPageSize = new() { DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = "Words per page" };
		private readonly ComboBox _myWordsQuickDates = new() { DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = "Quick added date filter" };
		private readonly Button _loadMoreWordsButton = new DarkButton { Text = "Load more", AccessibleName = "Load more words", Visible = false };
		private bool _settingQuickDates;
		private readonly RichTextBox _myWordsDetails = new() { ReadOnly = true, BorderStyle = BorderStyle.None, DetectUrls = false, AccessibleName = "Selected word details" };
		private readonly FlowLayoutPanel _myWordsActiveFilters = new() { Dock = DockStyle.Fill, AutoScroll = true, WrapContents = false };
		private readonly Label _myWordsStatus = new() { Dock = DockStyle.Fill, AutoEllipsis = true, ForeColor = UiTheme.Muted, TextAlign = ContentAlignment.MiddleLeft, AccessibleName = "Words status" };
		private readonly Label _myWordsFilterHint = new() { Dock = DockStyle.Fill, AutoEllipsis = true, ForeColor = UiTheme.Muted, TextAlign = ContentAlignment.MiddleLeft, AccessibleName = "Filter status" };
		private readonly Button _retryMyWords = new DarkButton { Text = "Retry", Visible = false, AccessibleName = "Retry loading words" };
		private readonly Button _retryWordDetails = new DarkButton { Text = "Retry details", Visible = false };
		private readonly Button _openWordDetails = new DarkButton { Text = "Details", Visible = false, Enabled = false, AccessibleName = "Show selected word details" };
		private Control _myWordsDetailsPanel;
		private Panel _myWordsDetailsHost;
		private bool _myWordsCompact;
		private bool _myWordsResultsFailed;
		private bool _myWordsResultsStale;
		private readonly Label _myWordsDateError = new() { Dock = DockStyle.Fill, ForeColor = UiTheme.Danger, AutoEllipsis = true, TextAlign = ContentAlignment.MiddleLeft, AccessibleName = "Date filter error" };
		private Action<bool> _setMyWordsDatesExpanded;
		private Action _updateMyWordsAuxiliaryRows;
		private GetWordsPagedRequest _displayedMyWordsFilters = new();
		private bool _loadingMyWords;

		public int MyWordsPageSize => _myWordsPageSize.SelectedItem is int size ? size : Constants.MyWordsPageSize;

		public int MyWordsFirstVisibleRow => Math.Max(0, MyWordsGrid.FirstDisplayedScrollingRowIndex);

		public void ShowMyWordDetails(WordDto? word, string message)
		{
			if (_myWordsResultsStale) return;

			_retryWordDetails.Visible = word is null && message.StartsWith("Could not load", StringComparison.Ordinal);
			if (word is null)
			{
				_myWordsDetails.Text = message;
				return;
			}

			var entries = string.Join(Environment.NewLine, word.Translations.Select(entry => $"{entry.Kind}: {entry.Text}"));
			_myWordsDetails.Text = $"{word.Value}\n\n{entries}\n\nDeck: {word.DictionaryName}\nLanguage: {FormatLanguageName(word.LanguageCode)}\nAdded: {word.DateAdded:d}";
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
				return $"{System.Globalization.CultureInfo.GetCultureInfo(code).EnglishName} ({code})";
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

			AddFilter("search", filters.Search is null ? null : $"Search: {filters.Search}");
			var deck = MyWordsDictionaryCombo.Items.Cast<DictionaryComboItem>().FirstOrDefault(item => item.Id == filters.DictionaryId);
			AddFilter("deck", filters.DictionaryId is null ? null : $"Deck: {deck}");
			AddFilter("language", filters.Language is null ? null : $"Language: {filters.Language}");
			AddFilter("from", filters.DateFrom is null ? null : $"From: {filters.DateFrom:d}");
			AddFilter("to", filters.DateTo is null ? null : $"To: {filters.DateTo:d}");
			UpdateMyWordsDraftIndicator();
			_updateMyWordsAuxiliaryRows?.Invoke();
		}

		private void AddFilter(string key, string? caption)
		{
			if (caption is null) return;

			var button = new WordFilterChip { Text = $"{caption}  ×", AutoSize = true, Height = 30, AccessibleName = $"Remove {caption} filter" };
			button.Click += (_, _) => RemoveMyWordsFilterRequested?.Invoke(this, key);
			_myWordsActiveFilters.Controls.Add(button);
		}

		public void ClearMyWordsFilter(string filter)
		{
			switch (filter)
			{
				case "search": MyWordsSearchBox.Clear(); break;
				case "deck": MyWordsDictionaryCombo.SelectedIndex = 0; break;
				case "language": MyWordsLanguageCombo.SelectedIndex = 0; break;
				case "from": MyWordsDateFromPicker.Checked = false; break;
				case "to": MyWordsDateToPicker.Checked = false; break;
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
			MyWordsPrevButton.Enabled = !loading && _myWordsHasPrevious;
			MyWordsNextButton.Enabled = !loading && _myWordsHasNext;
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

		private bool _myWordsHasPrevious;
		private bool _myWordsHasNext;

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
				Text = "Word details",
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
				dialog.ShowDialog(this);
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
			MyWordsApplyButton.AccessibleDescription = changed ? "Filters changed; apply to update results." : "Apply filters.";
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
				: $"{_currentMyWordsWords.Count} of {_myWordsTotalCount} words loaded";
			_myWordsHasPrevious = result.HasPreviousPage;
			_myWordsHasNext = result.HasNextPage;
			_loadMoreWordsButton.Visible = _myWordsHasNext;
			_loadMoreWordsButton.Enabled = !_loadingMyWords && _myWordsHasNext;
			MyWordsPrevButton.Enabled = !_loadingMyWords && _myWordsHasPrevious;
			MyWordsNextButton.Enabled = !_loadingMyWords && _myWordsHasNext;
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

			MyWordsPageLabel.Font = View.UiTheme.Small;
			MyWordsSearchBox.KeyDown += OnSearchKeyDown;
			_myWordsPageSize.Items.AddRange([10, 25, 50]);
			_myWordsPageSize.SelectedIndex = 0;
			_myWordsPageSize.SelectedIndexChanged += (_, _) => MyWordsPageSizeChanged?.Invoke(this, EventArgs.Empty);
			_myWordsQuickDates.Items.AddRange(["Any time", "Today", "Last 7 days", "Last 30 days", "Custom dates"]);
			_myWordsQuickDates.SelectedIndex = 0;
			_myWordsQuickDates.SelectedIndexChanged += OnMyWordsQuickDatesChanged;
			_loadMoreWordsButton.Click += (_, _) => NextWordPageRequested?.Invoke(this, EventArgs.Empty);
			_myWordsDetails.BackColor = UiTheme.Surface;
			_myWordsDetails.ForeColor = UiTheme.Ink;
			_myWordsDetails.Font = UiTheme.Body;
			_myWordsDetails.Text = "Select a word to see details.";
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
			MyWordsGrid.Font = View.UiTheme.Small;
			MyWordsGrid.ColumnHeadersDefaultCellStyle.Font = View.UiTheme.Body;
			MyWordsGrid.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.None;
			MyWordsGrid.RowTemplate.Height = 48;
			MyWordsGrid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;

			MyWordsGrid.Columns.AddRange(
				new DataGridViewTextBoxColumn { Name = "Value", DataPropertyName = "Value", HeaderText = "Word", FillWeight = 25, SortMode = DataGridViewColumnSortMode.Programmatic },
				new DataGridViewTextBoxColumn { Name = "Translation", DataPropertyName = "PrimaryTranslation", HeaderText = "Translation", FillWeight = 28, SortMode = DataGridViewColumnSortMode.Programmatic },
				new DataGridViewTextBoxColumn { Name = "DictionaryName", DataPropertyName = "DictionaryName", HeaderText = Constants.DeckLabel, FillWeight = 19, SortMode = DataGridViewColumnSortMode.Programmatic },
				new DataGridViewTextBoxColumn { Name = "LanguageCode", DataPropertyName = "LanguageCode", HeaderText = "Language", FillWeight = 14, MinimumWidth = 82, SortMode = DataGridViewColumnSortMode.Programmatic },
				new DataGridViewTextBoxColumn
				{
					Name = "DateAdded",
					DataPropertyName = "DateAdded",
					HeaderText = "Added",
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
			MyWordsGrid.AccessibleName = "Words list";
			MyWordsGrid.AccessibleDescription = "Press Control and 1 through 5 to sort by word, translation, deck, language or date. Press again to reverse the order.";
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
			return _myWordsDetailsPanel?.FindForm() ?? this;
		}

		private void PopulateMyWordsDictionaryFilter(IReadOnlyList<DictionaryDto> dictionaries)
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

		private void PopulateMyWordsLanguageFilter(IReadOnlyList<DictionaryDto> dictionaries)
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

		private void MyWordsPage_Enter(object sender, EventArgs e)
		{
			MyWordsPageEntered?.Invoke(this, EventArgs.Empty);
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

		private void MyWordsApplyButton_Click(object sender, EventArgs e)
		{
			ApplyWordFilterRequested?.Invoke(sender, e);
		}

		private void MyWordsResetButton_Click(object sender, EventArgs e)
		{
			ResetWordFilterRequested?.Invoke(sender, e);
		}

		private void MyWordsPrevButton_Click(object sender, EventArgs e)
		{
			PreviousWordPageRequested?.Invoke(sender, e);
		}

		private void MyWordsNextButton_Click(object sender, EventArgs e)
		{
			NextWordPageRequested?.Invoke(sender, e);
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

			MyWordsSortChanged?.Invoke(this, col);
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
				MyWordsGrid.AccessibleDescription = $"Sorted by {_myWordsSortColumn}, {(_myWordsSortDesc ? "descending" : "ascending")}. Press Control and 1 through 5 to sort.";
			}
		}
	}
}
