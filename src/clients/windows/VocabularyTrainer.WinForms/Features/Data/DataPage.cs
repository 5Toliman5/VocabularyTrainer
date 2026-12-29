using VocabularyTrainer.WinForms.Features.Shell;
using VocabularyTrainer.WinForms.Preferences;
using VocabularyTrainer.WinForms.Shared;
using VocabularyTrainer.WinForms.Styling;

namespace VocabularyTrainer.WinForms.Features.Data
{
	// Built in code rather than in the designer: layout panels size themselves to the font, so the page
	// stays readable regardless of DPI scaling.
	internal sealed class DataPage : PageControl, IDataView
	{
		private readonly WordDeletionPreference _wordDeletionPreference;
		private DarkCheckBox _confirmWordDeletionOption = null!;
		private Label _databaseFile = null!;

		public DataPage(WordDeletionPreference wordDeletionPreference)
		{
			_wordDeletionPreference = wordDeletionPreference;
			_wordDeletionPreference.Changed += (_, _) => ShowWordDeletionPreference();
		}

		public event EventHandler? SaveCopyRequested;

		public event EventHandler? RestoreRequested;

		public string? AskCopyTarget() => CopyDialogs.Save(FindForm());

		public string? AskCopySource() => CopyDialogs.Open(FindForm());

		public void ShowDatabasePath(string path)
		{
			_databaseFile.Text = string.Format(Constants.DatabaseFile, path);
			_toolTip.SetToolTip(_databaseFile, path);
		}

		public void ShowWordDeletionPreference() => _confirmWordDeletionOption.Checked = !_wordDeletionPreference.SkipConfirmation;

		public void BuildLayout()
		{
			var cards = CreateStack(
				CreateCopyGroup(),
				CreateRestoreGroup(),
				CreatePreferencesGroup(),
				CreateVersionLabel()
			);
			cards.Dock = DockStyle.None;
			cards.Font = UiTheme.Body;

			var scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
			scroll.Controls.Add(cards);
			scroll.ClientSizeChanged += (_, _) => FitColumn(scroll, cards);
			FitColumn(scroll, cards);

			var page = PageLayout(Constants.DataPage);
			Put(page, scroll, 0, 1);
		}

		private void SaveWordDeletionPreference()
		{
			var saved = _wordDeletionPreference.SetSkip(!_confirmWordDeletionOption.Checked);
			ShowWordDeletionPreference();
			if (!saved) Messages.ShowError(Constants.PreferenceSaveFailed);
		}

		private static Control CreateVersionLabel()
		{
			var version = typeof(DataPage).Assembly.GetName().Version!.ToString(3);
			return new Label { Text = string.Format(Constants.AppVersion, version), ForeColor = UiTheme.Muted, Font = UiTheme.Small, Height = 28, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter };
		}

		// One readable column: forms stretched over the whole window are hard to scan.
		private static void FitColumn(Panel scroll, Control column)
		{
			var width = Math.Max(1, Math.Min(620 * scroll.DeviceDpi / 96, scroll.ClientSize.Width));
			column.MinimumSize = new Size(width, 0);
			column.MaximumSize = new Size(width, 0);
			column.Left = (scroll.ClientSize.Width - width) / 2;
		}

		private Control CreateCopyGroup()
		{
			var grid = CreateGrid();
			AddHint(grid, Constants.CopyDescription);
			// The path is long and has no spaces to wrap at.
			_databaseFile = new Label { AutoEllipsis = true, Height = 24, Dock = DockStyle.Fill, ForeColor = UiTheme.Muted, Font = UiTheme.Small, Margin = new Padding(0, 0, 0, 8) };
			grid.Controls.Add(_databaseFile);

			var button = CreateButton(Constants.SaveCopy, () => SaveCopyRequested?.Invoke(this, EventArgs.Empty));
			_toolTip.SetToolTip(button, Constants.SaveCopyHint);
			AddButton(grid, button);

			return CreateGroup(Constants.CopyHeading, grid);
		}

		private Control CreateRestoreGroup()
		{
			var grid = CreateGrid();
			AddHint(grid, Constants.RestoreDescription);

			var button = CreateButton(Constants.RestoreCopy, () => RestoreRequested?.Invoke(this, EventArgs.Empty));
			_toolTip.SetToolTip(button, Constants.RestoreCopyHint);
			AddButton(grid, button);

			return CreateGroup(Constants.RestoreHeading, grid);
		}

		private Control CreatePreferencesGroup()
		{
			var grid = CreateGrid();
			_confirmWordDeletionOption = new DarkCheckBox
			{
				Text = Constants.ConfirmWordDeletion,
				AutoSize = true,
				Checked = true,
				Dock = DockStyle.Fill
			};
			_confirmWordDeletionOption.CheckedChanged += (_, _) => SaveWordDeletionPreference();
			grid.Controls.Add(_confirmWordDeletionOption);
			return CreateGroup(Constants.Preferences, grid);
		}

		private static void AddHint(TableLayoutPanel grid, string text)
		{
			var hint = new Label
			{
				Text = text,
				AutoSize = true,
				Dock = DockStyle.Fill,
				ForeColor = UiTheme.Muted,
				Font = UiTheme.Small,
				Margin = new Padding(0, 0, 0, 10),
			};
			grid.Controls.Add(hint);
		}

		// onClick reads the event field at click time; passing the event itself here would capture null.
		private static DarkButton CreateButton(string text, Action onClick)
		{
			var button = new DarkButton
			{
				Text = text,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Padding = new Padding(10, 4, 10, 4),
			};

			button.Click += (_, _) => onClick();
			return button;
		}

		private static void AddButton(TableLayoutPanel grid, Button button)
		{
			var row = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill };
			row.Controls.Add(button);
			grid.Controls.Add(row);
		}

		private static TableLayoutPanel CreateStack(params Control[] groups)
		{
			var stack = CreateGrid();
			stack.AutoSizeMode = AutoSizeMode.GrowAndShrink;
			stack.Controls.AddRange(groups);
			return stack;
		}

		private static TableLayoutPanel CreateGrid()
		{
			var grid = new TableLayoutPanel
			{
				Dock = DockStyle.Fill,
				ColumnCount = 1,
				AutoSize = true,
			};

			grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
			return grid;
		}

		private static Control CreateGroup(string title, Control content)
		{
			var group = new TableLayoutPanel
			{
				Dock = DockStyle.Top,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				ColumnCount = 1,
				BackColor = UiTheme.Surface,
				Padding = new Padding(16),
				Margin = new Padding(0, 0, 12, 12),
			};

			group.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
			group.Controls.Add(new Label { Text = title, Font = UiTheme.Section, AutoSize = true, Margin = new Padding(0, 0, 0, 12) });
			group.Controls.Add(content);
			return group;
		}
	}
}
