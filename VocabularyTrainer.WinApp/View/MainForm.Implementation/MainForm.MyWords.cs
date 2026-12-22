using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.WinApp.Infrastructure;

namespace VocabularyTrainer.WinApp
{
	public partial class MainForm
	{
		private IReadOnlyList<WordDto> _currentMyWordsWords = [];
		private string _myWordsSortColumn = "DateAdded";
		private bool _myWordsSortDesc = true;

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

		public void LoadMyWordsPage(PagedResult<WordDto> result)
		{
			_currentMyWordsWords = result.Items;
			MyWordsGrid.DataSource = result.Items.ToList();
			MyWordsGrid.ClearSelection();

			UpdateSortGlyph();

			MyWordsPageLabel.Text = result.TotalCount == 0
				? Constants.NoWordsMatchFilter
				: $"Page {result.Page} of {result.TotalPages}  ({result.TotalCount} words)";
			MyWordsPrevButton.Enabled = result.HasPreviousPage;
			MyWordsNextButton.Enabled = result.HasNextPage;
		}

		private void InitializeMyWordsGrid()
		{
			MyWordsDateFromPicker.Format = DateTimePickerFormat.Custom;
			MyWordsDateToPicker.Format = DateTimePickerFormat.Custom;

			MyWordsDateFromPicker.CustomFormat = MyWordsDateToPicker.CustomFormat = "dd.MM.yy";

			MyWordsPageLabel.AutoSize = false;
			MyWordsPageLabel.AutoEllipsis = true;
			MyWordsPageLabel.Width = MyWordsNextButton.Left - MyWordsPageLabel.Left;

			MyWordsPageLabel.Font = new Font("Segoe UI", 10F);
			MyWordsPageLabel.TextAlign = ContentAlignment.MiddleCenter;
			MyWordsPageLabel.Height = MyWordsNextButton.Height;

			MyWordsPageLabel.Top = MyWordsNextButton.Top;
			MyWordsPrevButton.Top = MyWordsNextButton.Top;

			MyWordsPrevButton.Height = MyWordsNextButton.Height;
			MyWordsSearchBox.KeyDown += OnSearchKeyDown;

			MyWordsGrid.AutoGenerateColumns = false;
			MyWordsGrid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
			MyWordsGrid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
			MyWordsGrid.MultiSelect = false;
			MyWordsGrid.ReadOnly = true;
			MyWordsGrid.AllowUserToAddRows = false;
			MyWordsGrid.AllowUserToDeleteRows = false;
			MyWordsGrid.RowHeadersVisible = false;
			MyWordsGrid.Font = new Font("Segoe UI", 9F);
			MyWordsGrid.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
			MyWordsGrid.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.DisplayedCellsExceptHeaders;
			MyWordsGrid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;

			MyWordsGrid.Columns.AddRange(
				new DataGridViewTextBoxColumn { Name = "Value", DataPropertyName = "Value", HeaderText = "Word", FillWeight = 25, SortMode = DataGridViewColumnSortMode.Programmatic },
				new DataGridViewTextBoxColumn { Name = "Translation", DataPropertyName = "PrimaryTranslation", HeaderText = "Translation", FillWeight = 28, SortMode = DataGridViewColumnSortMode.Programmatic },
				new DataGridViewTextBoxColumn { Name = "DictionaryName", DataPropertyName = "DictionaryName", HeaderText = "Dictionary", FillWeight = 19, SortMode = DataGridViewColumnSortMode.Programmatic },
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
			MyWordsGrid.CellDoubleClick += OnWordDoubleClick;

			var edit = new Button
			{
				Text = Constants.EditWord,
				Size = MyWordsDeleteButton.Size,
				Left = (MyWordsNextButton.Right + MyWordsDeleteButton.Left - MyWordsDeleteButton.Width) / 2,
				Top = MyWordsDeleteButton.Top,
				Enabled = false
			};

			edit.Click += (_, _) => EditWordRequested?.Invoke(this, EventArgs.Empty);
			_toolTip.SetToolTip(edit, Constants.EditWordHint);
			MyWordsPage.Controls.Add(edit);

			Control[] footer = [MyWordsPrevButton, MyWordsPageLabel, MyWordsNextButton, edit, MyWordsDeleteButton];

			foreach (var control in footer)
			{
				control.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
			}

			MyWordsDeleteButton.Enabled = false;
			MyWordsGrid.SelectionChanged += UpdateActions;

			void UpdateActions(object? sender, EventArgs args)
			{
				edit.Enabled = MyWordsDeleteButton.Enabled = SelectedMyWordsWord is not null;
			}
		}

		private void OnSearchKeyDown(object? sender, KeyEventArgs args)
		{
			if (args.KeyCode != Keys.Enter) return;

			args.SuppressKeyPress = true;
			ApplyWordFilterRequested?.Invoke(this, EventArgs.Empty);
		}

		private void OnWordDoubleClick(object? sender, DataGridViewCellEventArgs args)
		{
			if (args.RowIndex < 0) return;

			EditWordRequested?.Invoke(this, EventArgs.Empty);
		}

		public UpdateWordRequest? EditWord(WordDto word)
		{
			using var dialog = new EditWordForm(word);

			return dialog.ShowDialog(this) == DialogResult.OK
				? dialog.EditedWord
				: null;
		}

		private void PopulateMyWordsDictionaryFilter(IReadOnlyList<DictionaryDto> dictionaries)
		{
			var previousId = MyWordsDictionaryId;

			MyWordsDictionaryCombo.Items.Clear();
			MyWordsDictionaryCombo.Items.Add(new DictionaryComboItem(null, "All dictionaries"));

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
			if (MyWordsGrid.SelectedRows.Count == 0)
			{
				return;
			}

			var word = MyWordsGrid.SelectedRows[0].Cells["Value"].Value?.ToString() ?? string.Empty;

			var confirm = MessageBox.Show(
				string.Format(Constants.DeleteWordConfirmation, word),
				"Delete word",
				MessageBoxButtons.YesNo,
				MessageBoxIcon.Warning,
				MessageBoxDefaultButton.Button2
			);

			if (confirm == DialogResult.Yes)
			{
				DeleteMyWordsWordRequested?.Invoke(sender, e);
			}
		}

		private void MyWordsGrid_ColumnHeaderMouseClick(object? sender, DataGridViewCellMouseEventArgs e)
		{
			var col = MyWordsGrid.Columns[e.ColumnIndex].Name;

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
			}
		}
	}
}
