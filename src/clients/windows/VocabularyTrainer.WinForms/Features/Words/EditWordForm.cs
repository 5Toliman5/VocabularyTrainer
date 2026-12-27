using Common;
using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.WinForms.Shared;
using VocabularyTrainer.WinForms.Styling;

namespace VocabularyTrainer.WinForms.Features.Words
{
	internal sealed class EditWordForm : Form
	{
		private readonly ToolTip _hints = new();
		private readonly WordDto _original;
		private readonly TextBox _value = new() { Dock = DockStyle.Fill, MaxLength = ValidationLimits.WordLength };
		private readonly DataGridView _entries = new()
		{
			Dock = DockStyle.Fill,
			AllowUserToAddRows = false,
			AllowUserToDeleteRows = false,
			MultiSelect = false,
			RowHeadersVisible = false,
			AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells,
			BackgroundColor = UiTheme.Surface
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
			UiTheme.StyleForm(this);
			UiTheme.StyleToolTip(_hints);
			UiTheme.SetMinimumSize(this, new Size(580, 420));
			ClientSize = new Size(740, 490);

			_value.Text = word.Value;
			_hints.SetToolTip(_value, Constants.WordHint);
			_hints.SetToolTip(_entries, Constants.EntryHint);

			ConfigureEntries();

			var layout = new TableLayoutPanel
			{
				Dock = DockStyle.Fill,
				ColumnCount = 1,
				RowCount = 6,
				Padding = new Padding(24)
			};

			layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

			for (var row = 0; row < layout.RowCount; row++)
			{
				var sizing = row == 3
					? new RowStyle(SizeType.Percent, 100)
					: new RowStyle(SizeType.AutoSize);

				layout.RowStyles.Add(sizing);
			}

			layout.Controls.Add(new Label { Text = Constants.WordLabel, Font = UiTheme.Section, AutoSize = true });
			layout.Controls.Add(_value);
			layout.Controls.Add(new Label { Text = Constants.EntryHint, ForeColor = UiTheme.Muted, Font = UiTheme.Small, AutoSize = true });

			layout.Controls.Add(_entries);
			layout.Controls.Add(CreateEntryActions(out var remove));
			layout.Controls.Add(CreateDialogActions(out var save));

			Controls.Add(layout);
			UiTheme.StyleControls(this, [save], [remove]);
			ResumeLayout(true);
		}

		private void ConfigureEntries()
		{
			var kind = new DataGridViewComboBoxColumn
			{
				HeaderText = Constants.EntryKind,
				DataSource = Enum.GetValues<TranslationKind>().Select(value => new KindItem(value, TranslationKindNames.Of(value))).ToList(),
				ValueMember = nameof(KindItem.Value),
				DisplayMember = nameof(KindItem.Name),
				FlatStyle = FlatStyle.Flat,
				AutoSizeMode = DataGridViewAutoSizeColumnMode.AllCells,
				MinimumWidth = 150,
				SortMode = DataGridViewColumnSortMode.NotSortable
			};

			var text = new DataGridViewTextBoxColumn
			{
				HeaderText = Constants.EntryText,
				AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill,
				MaxInputLength = ValidationLimits.TranslationLength,
				DefaultCellStyle = { WrapMode = DataGridViewTriState.True },
				SortMode = DataGridViewColumnSortMode.NotSortable
			};

			_entries.Columns.AddRange(kind, text);

			foreach (var entry in _original.Translations)
			{
				_entries.Rows.Add(entry.Kind, entry.Text);
			}
		}

		private sealed record KindItem(TranslationKind Value, string Name);

		private FlowLayoutPanel CreateEntryActions(out Button remove)
		{
			var panel = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill };

			panel.Controls.Add(CreateButton(Constants.AddEntry, AddEntry));
			remove = CreateButton(Constants.RemoveEntry, RemoveEntry);
			panel.Controls.Add(remove);

			return panel;
		}

		private FlowLayoutPanel CreateDialogActions(out Button save)
		{
			var panel = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.RightToLeft, Dock = DockStyle.Fill };
			var cancel = CreateButton(Constants.CancelWord, (_, _) => DialogResult = DialogResult.Cancel);

			CancelButton = cancel;
			panel.Controls.Add(cancel);
			save = CreateButton(Constants.SaveWord, Save);
			panel.Controls.Add(save);

			return panel;
		}

		private Button CreateButton(string label, EventHandler handler)
		{
			var button = new DarkButton { AutoSize = true, Text = label, Padding = new Padding(12, 5, 12, 5) };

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
