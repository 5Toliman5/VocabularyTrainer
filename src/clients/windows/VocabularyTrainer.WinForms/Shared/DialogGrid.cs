using VocabularyTrainer.WinForms.Styling;

namespace VocabularyTrainer.WinForms.Shared
{
	internal sealed class DialogGrid : TableLayoutPanel
	{
		public DialogGrid()
		{
			Dock = DockStyle.Fill;
			AutoScroll = true;
			Padding = new Padding(22);
			BackColor = UiTheme.Surface;

			ColumnCount = 2;
			ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
			ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
		}

		public void AddField(int row, string caption, Control input)
		{
			var label = new Label
			{
				Text = caption,
				AutoSize = true,
				Anchor = AnchorStyles.Left,
				ForeColor = UiTheme.Muted,
				Font = UiTheme.Small
			};

			input.Anchor = AnchorStyles.Left | AnchorStyles.Right;
			input.AccessibleName = caption;
			Controls.Add(label, 0, row);
			AddAction(row, input);
		}

		public void AddAction(int row, Control control)
		{
			RowStyles.Add(new RowStyle(SizeType.AutoSize));
			control.Margin = new Padding(12, 6, 0, 6);

			Controls.Add(control, 1, row);
		}
	}
}
