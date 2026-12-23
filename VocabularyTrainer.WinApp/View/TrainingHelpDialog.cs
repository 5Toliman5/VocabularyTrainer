using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.WinApp.Infrastructure;

namespace VocabularyTrainer.WinApp.View
{
	internal sealed class TrainingHelpDialog : Form
	{
		private readonly List<Label> _bodyLabels = [];
		private readonly Panel _scroll;

		public TrainingHelpDialog(string? algorithm, string? deckName, bool mixed)
		{
			SuspendLayout();
			AutoScaleDimensions = new SizeF(96, 96);
			AutoScaleMode = AutoScaleMode.Dpi;
			UiTheme.StyleForm(this);
			UiTheme.SetMinimumSize(this, new Size(520, 380));
			ClientSize = new Size(680, 620);
			StartPosition = FormStartPosition.CenterParent;
			Text = Constants.TrainingHelpTitle;
			ShowInTaskbar = false;
			MinimizeBox = false;
			MaximizeBox = false;

			var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Padding = new Padding(24) };
			layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
			layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 72));
			layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
			layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));

			var heading = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
			heading.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
			heading.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
			heading.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
			heading.Controls.Add(new Label { Text = Constants.TrainingHelpTitle, Font = UiTheme.Heading, ForeColor = UiTheme.Ink, Dock = DockStyle.Fill }, 0, 0);
			var context = string.IsNullOrEmpty(deckName)
				? Constants.AllDecks
				: deckName;
			heading.Controls.Add(new Label { Text = string.Format(Constants.TrainingHelpCurrentDeck, context), ForeColor = UiTheme.Muted, AutoEllipsis = true, Dock = DockStyle.Fill }, 0, 1);
			layout.Controls.Add(heading, 0, 0);

			_scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = UiTheme.Surface, Padding = new Padding(18) };
			var content = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 1 };
			content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
			_scroll.Controls.Add(content);
			layout.Controls.Add(_scroll, 0, 1);

			if (mixed)
			{
				AddSection(content, Constants.TrainingHelpAllAlgorithmsTitle, Constants.TrainingHelpMixed);
				AddSection(content, Constants.TrainingHelpWeightTitle, Constants.TrainingHelpWeight);
				AddSection(content, Constants.TrainingHelpSm2Title, Constants.TrainingHelpSm2);
			}
			else if (string.Equals(algorithm, AlgorithmCodes.WeightBased, StringComparison.OrdinalIgnoreCase))
			{
				AddSection(content, Constants.TrainingHelpWeightTitle, Constants.TrainingHelpWeight);
			}
			else if (string.Equals(algorithm, AlgorithmCodes.Sm2, StringComparison.OrdinalIgnoreCase))
			{
				AddSection(content, Constants.TrainingHelpSm2Title, Constants.TrainingHelpSm2);
			}
			else
			{
				AddSection(content, Constants.TrainingHelpAlgorithmTitle, Constants.TrainingHelpUnknown);
			}

			AddSection(content, Constants.TrainingHelpControlsTitle, Constants.TrainingHelpControls);
			_scroll.SizeChanged += (_, _) => ResizeBodyLabels();
			ResizeBodyLabels();

			var close = new DarkButton { Text = Constants.TrainingHelpClose, DialogResult = DialogResult.OK, Size = new Size(120, 38), Anchor = AnchorStyles.Right };
			UiTheme.StyleButton(close, primary: true);
			layout.Controls.Add(close, 0, 2);
			AcceptButton = close;
			CancelButton = close;
			Controls.Add(layout);
			ResumeLayout(true);
		}

		private void AddSection(TableLayoutPanel content, string title, string body)
		{
			var heading = new Label { Text = title, Font = UiTheme.Section, ForeColor = UiTheme.Accent, AutoSize = true, Margin = new Padding(0, 0, 0, 8) };
			var label = new Label { Text = body, Font = UiTheme.Body, ForeColor = UiTheme.Ink, AutoSize = true, Margin = new Padding(0, 0, 0, 22) };
			_bodyLabels.Add(label);
			content.Controls.Add(heading);
			content.Controls.Add(label);
		}

		private void ResizeBodyLabels()
		{
			var width = Math.Max(1, _scroll.ClientSize.Width - _scroll.Padding.Horizontal - SystemInformation.VerticalScrollBarWidth - 8);
			foreach (var label in _bodyLabels)
			{
				label.MaximumSize = new Size(width, 0);
			}
		}
	}
}
