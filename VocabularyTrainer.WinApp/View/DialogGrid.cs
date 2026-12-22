namespace VocabularyTrainer.WinApp.View
{
	internal sealed class DialogGrid : TableLayoutPanel
	{
		public DialogGrid()
		{
			Dock = DockStyle.Fill;
			AutoScroll = true;
			Padding = new Padding(10);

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
				Anchor = AnchorStyles.Left
			};

			input.Anchor = AnchorStyles.Left | AnchorStyles.Right;
			Controls.Add(label, 0, row);
			AddAction(row, input);
		}

		public void AddAction(int row, Control control)
		{
			RowStyles.Add(new RowStyle(SizeType.AutoSize));
			control.Margin = new Padding(6, 5, 6, 5);

			Controls.Add(control, 1, row);
		}
	}
}
