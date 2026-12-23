using VocabularyTrainer.WinApp.Infrastructure;

namespace VocabularyTrainer.WinApp.View
{
	internal sealed class ConfirmationDialog : Form
	{
		private readonly CheckBox _skip;

		public bool SkipFutureConfirmations => _skip?.Checked == true;

		public ConfirmationDialog(string title, string message, string confirmLabel, string word = null, bool allowSkip = true)
		{
			SuspendLayout();
			AutoScaleDimensions = new SizeF(96, 96);
			AutoScaleMode = AutoScaleMode.Dpi;
			UiTheme.StyleForm(this);
			StartPosition = FormStartPosition.CenterParent;
			FormBorderStyle = FormBorderStyle.FixedDialog;
			MinimizeBox = MaximizeBox = false;
			ShowInTaskbar = false;
			Text = title;
			ClientSize = word is null
				? new Size(480, 226)
				: new Size(480, 284);

			var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, Padding = new Padding(22) };
			layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
			layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
			layout.Controls.Add(new Label { Text = title, Font = UiTheme.Heading, ForeColor = UiTheme.Danger, Dock = DockStyle.Fill });

			if (word is not null)
			{
				var card = new Label { Text = word, AutoEllipsis = true, Dock = DockStyle.Fill, Font = UiTheme.Section, ForeColor = UiTheme.Ink, TextAlign = ContentAlignment.MiddleLeft };
				layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));
				layout.Controls.Add(card);
			}

			layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
			layout.Controls.Add(new Label { Text = message, ForeColor = UiTheme.Ink, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft });

			if (word is not null && allowSkip)
			{
				_skip = new DarkCheckBox { Text = Constants.DontAskForWordDeletion, AutoSize = true, Dock = DockStyle.Fill };
				layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
				layout.Controls.Add(_skip);
			}

			var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, WrapContents = false };
			var confirm = new DarkButton { Text = confirmLabel, DialogResult = DialogResult.OK, Size = new Size(120, 38) };
			var cancel = new DarkButton { Text = Constants.CancelWord, DialogResult = DialogResult.Cancel, Size = new Size(120, 38) };
			actions.Controls.AddRange([confirm, cancel]);
			layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
			layout.Controls.Add(actions);

			AcceptButton = cancel;
			CancelButton = cancel;
			Controls.Add(layout);
			UiTheme.StyleControls(this, danger: [confirm]);
			Shown += (_, _) => cancel.Focus();
			ResumeLayout(true);
		}
	}
}
