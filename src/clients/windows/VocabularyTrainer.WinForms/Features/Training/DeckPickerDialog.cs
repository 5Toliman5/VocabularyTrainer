using System.Drawing.Drawing2D;
using VocabularyTrainer.WinForms.Shared;
using VocabularyTrainer.WinForms.Styling;

namespace VocabularyTrainer.WinForms.Features.Training
{
	internal sealed record DeckChoice(int? Id, string Name, string Details, Color Color, long Count);

	internal sealed class DeckPickerDialog : Form
	{
		public int? SelectedDeckId { get; private set; }

		public DeckPickerDialog(IReadOnlyList<DeckChoice> choices, int? selectedId)
		{
			SuspendLayout();
			AutoScaleDimensions = new SizeF(96, 96);
			AutoScaleMode = AutoScaleMode.Dpi;
			UiTheme.StyleForm(this);
			UiTheme.SetMinimumSize(this, new Size(440, 300));
			ClientSize = new Size(650, 500);
			StartPosition = FormStartPosition.CenterParent;
			Text = Constants.ChooseDeck;
			ShowInTaskbar = false;
			MinimizeBox = false;
			MaximizeBox = false;

			var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Padding = new Padding(20) };
			layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
			layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
			layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
			layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
			layout.Controls.Add(new Label { Text = Constants.ChooseDeck, Font = UiTheme.Heading, ForeColor = UiTheme.Ink, Dock = DockStyle.Fill }, 0, 0);

			var decks = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoScroll = true, WrapContents = true, Padding = new Padding(0, 4, 0, 4) };
			foreach (var choice in choices)
			{
				var tile = new DeckTile(choice, choice.Id == selectedId);
				tile.Click += (_, _) => SelectDeck(choice.Id);
				decks.Controls.Add(tile);
			}

			layout.Controls.Add(decks, 0, 1);
			var cancel = new DarkButton { Text = Constants.CancelWord, DialogResult = DialogResult.Cancel, Size = new Size(110, 38), Anchor = AnchorStyles.Right };
			UiTheme.StyleButton(cancel);
			CancelButton = cancel;
			layout.Controls.Add(cancel, 0, 2);
			Controls.Add(layout);
			ResumeLayout(true);
		}

		private void SelectDeck(int? id)
		{
			SelectedDeckId = id;
			DialogResult = DialogResult.OK;
			Close();
		}

		private sealed class DeckTile : Button
		{
			private readonly DeckChoice _choice;
			private readonly bool _selected;
			private bool _hovered;

			public DeckTile(DeckChoice choice, bool selected)
			{
				_choice = choice;
				_selected = selected;
				Text = choice.Name;
				AccessibleName = choice.Name;
				AccessibleDescription = selected
					? $"{choice.Details}, {Constants.SelectedDeck}"
					: choice.Details;
				Size = new Size(180, 148);
				Margin = new Padding(5);
				FlatStyle = FlatStyle.Flat;
				Cursor = Cursors.Hand;
				UseVisualStyleBackColor = false;
				SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
			}

			protected override void OnMouseEnter(EventArgs e)
			{
				base.OnMouseEnter(e);
				_hovered = true;
				Invalidate();
			}

			protected override void OnMouseLeave(EventArgs e)
			{
				base.OnMouseLeave(e);
				_hovered = false;
				Invalidate();
			}

			protected override void OnGotFocus(EventArgs e)
			{
				base.OnGotFocus(e);
				Invalidate();
			}

			protected override void OnLostFocus(EventArgs e)
			{
				base.OnLostFocus(e);
				Invalidate();
			}

			protected override void OnPaint(PaintEventArgs e)
			{
				var scale = DeviceDpi / 96f;
				var background = _selected
					? UiTheme.Selected
					: _hovered
						? UiTheme.AlternateSurface
						: UiTheme.Surface;
				e.Graphics.Clear(background);
				e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
				using var border = new Pen(_selected
					? UiTheme.Accent
					: UiTheme.Border
				);
				e.Graphics.DrawRectangle(border, 0, 0, Width - 1, Height - 1);
				if (Focused && ShowFocusCues)
				{
					var focus = Rectangle.Inflate(ClientRectangle, -4, -4);
					ControlPaint.DrawFocusRectangle(e.Graphics, focus);
				}
				if (_selected)
				{
					var marker = Rectangle.FromLTRB(Width - (int)(28 * scale), (int)(4 * scale), Width - (int)(5 * scale), (int)(28 * scale));
					TextRenderer.DrawText(e.Graphics, "✓", UiTheme.Body, marker, UiTheme.Accent,
						TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
				}

				var deckWidth = Math.Min(112 * scale, Width - 24 * scale);
				var deck = new RectangleF((Width - deckWidth) / 2 - 3 * scale, 12 * scale, deckWidth, deckWidth * 0.59f);
				DeckVisuals.Stack(e.Graphics, deck, _choice.Color, string.Empty, (int)Math.Min(_choice.Count, 7));

				var title = Rectangle.FromLTRB((int)(6 * scale), (int)(91 * scale), Width - (int)(6 * scale), (int)(126 * scale));
				TextRenderer.DrawText(e.Graphics, _choice.Name, Font, title, UiTheme.Ink,
					TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
				var details = Rectangle.FromLTRB(2, (int)(126 * scale), Width - 2, Height);
				TextRenderer.DrawText(e.Graphics, _choice.Details, UiTheme.Small, details, UiTheme.Muted,
					TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
			}
		}
	}
}
