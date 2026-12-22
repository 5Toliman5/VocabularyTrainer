using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.WinApp.Infrastructure;

namespace VocabularyTrainer.WinApp
{
	internal sealed class EditWordForm : Form
	{
		private readonly ToolTip _hints = new();
		private readonly WordDto _original;
		private readonly TextBox _value = new() { Dock = DockStyle.Fill, MaxLength = 200 };
		private readonly DataGridView _entries = new()
		{
			Dock = DockStyle.Fill,
			AllowUserToAddRows = false,
			AllowUserToDeleteRows = false,
			MultiSelect = false,
			RowHeadersVisible = false,
			AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells,
			BackgroundColor = SystemColors.Window
		};

		public UpdateWordRequest? EditedWord { get; private set; }

		public EditWordForm(WordDto word)
		{
			SuspendLayout();
			AutoScaleDimensions = new SizeF(96, 96);
			_original = word;
			Text = $"{Constants.EditWord} — {word.DictionaryName}";
			StartPosition = FormStartPosition.CenterParent;

			AutoScaleMode = AutoScaleMode.Dpi;
			MinimumSize = new Size(540, 380);
			ClientSize = new Size(680, 440);

			_value.Text = word.Value;
			_hints.SetToolTip(_value, Constants.WordHint);
			_hints.SetToolTip(_entries, Constants.EntryHint);

			ConfigureEntries();

			var layout = new TableLayoutPanel
			{
				Dock = DockStyle.Fill,
				ColumnCount = 1,
				RowCount = 6,
				Padding = new Padding(12)
			};

			layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

			for (var row = 0; row < layout.RowCount; row++)
			{
				var sizing = row == 3
					? new RowStyle(SizeType.Percent, 100)
					: new RowStyle(SizeType.AutoSize);

				layout.RowStyles.Add(sizing);
			}

			layout.Controls.Add(new Label { Text = Constants.WordLabel, AutoSize = true });
			layout.Controls.Add(_value);
			layout.Controls.Add(new Label { Text = Constants.EntryHint, AutoSize = true });

			layout.Controls.Add(_entries);
			layout.Controls.Add(CreateEntryActions());
			layout.Controls.Add(CreateDialogActions());

			Controls.Add(layout);
			ResumeLayout(true);
		}

		private void ConfigureEntries()
		{
			var kind = new DataGridViewComboBoxColumn
			{
				HeaderText = Constants.EntryKind,
				DataSource = Enum.GetValues<TranslationKind>(),
				AutoSizeMode = DataGridViewAutoSizeColumnMode.AllCells,
				MinimumWidth = 150,
				SortMode = DataGridViewColumnSortMode.NotSortable
			};

			var text = new DataGridViewTextBoxColumn
			{
				HeaderText = Constants.EntryText,
				AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill,
				MaxInputLength = 500,
				DefaultCellStyle = { WrapMode = DataGridViewTriState.True },
				SortMode = DataGridViewColumnSortMode.NotSortable
			};

			_entries.Columns.AddRange(kind, text);

			foreach (var entry in _original.Translations)
			{
				_entries.Rows.Add(entry.Kind, entry.Text);
			}
		}

		private FlowLayoutPanel CreateEntryActions()
		{
			var panel = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill };

			panel.Controls.Add(CreateButton(Constants.AddEntry, AddEntry));
			panel.Controls.Add(CreateButton(Constants.RemoveEntry, RemoveEntry));

			return panel;
		}

		private FlowLayoutPanel CreateDialogActions()
		{
			var panel = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.RightToLeft, Dock = DockStyle.Fill };
			var cancel = CreateButton(Constants.CancelWord, (_, _) => DialogResult = DialogResult.Cancel);

			CancelButton = cancel;
			panel.Controls.Add(cancel);
			panel.Controls.Add(CreateButton(Constants.SaveWord, Save));

			return panel;
		}

		private Button CreateButton(string label, EventHandler handler)
		{
			var button = new Button { AutoSize = true, Text = label, Padding = new Padding(8, 3, 8, 3) };

			button.Click += handler;
			_hints.SetToolTip(button, label);

			return button;
		}

		private void AddEntry(object? sender, EventArgs args)
		{
			var index = _entries.Rows.Add(TranslationKind.Translation, string.Empty);

			_entries.CurrentCell = _entries.Rows[index].Cells[1];
			_entries.BeginEdit(true);
		}

		private void RemoveEntry(object? sender, EventArgs args)
		{
			if (_entries.CurrentRow is null) return;

			_entries.Rows.RemoveAt(_entries.CurrentRow.Index);
		}

		private void Save(object? sender, EventArgs args)
		{
			if (!_entries.EndEdit()) return;

			List<WordTranslationDto> entries = [];

			foreach (DataGridViewRow row in _entries.Rows)
			{
				var text = row.Cells[1].Value?.ToString()?.Trim();

				if (string.IsNullOrEmpty(text) || row.Cells[0].Value is not TranslationKind kind)
				{
					_entries.CurrentCell = row.Cells[1];
					MessageBox.Show(this, Constants.EmptyEntry, Constants.ValidationCaption);
					return;
				}

				entries.Add(new WordTranslationDto(text, kind));
			}

			if (string.IsNullOrWhiteSpace(_value.Text))
			{
				_value.Focus();
				MessageBox.Show(this, Constants.EmptyEntry, Constants.ValidationCaption);
				return;
			}

			if (!entries.Any(entry => entry.Kind == TranslationKind.Translation))
			{
				MessageBox.Show(this, Constants.TranslationRequired, Constants.ValidationCaption);
				return;
			}

			EditedWord = new UpdateWordRequest(_original.Id, _value.Text.Trim(), entries, _original.DateModified);
			DialogResult = DialogResult.OK;
		}

		protected override void Dispose(bool disposing)
		{
			if (disposing) _hints.Dispose();

			base.Dispose(disposing);
		}
	}
}
