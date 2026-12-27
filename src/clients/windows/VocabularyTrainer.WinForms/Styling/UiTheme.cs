using VocabularyTrainer.WinForms.Features.Training.Table;
using VocabularyTrainer.WinForms.Preferences;

namespace VocabularyTrainer.WinForms.Styling
{
	internal static class UiTheme
	{
		// Declared first: every colour below is read from the palette chosen at startup.
		public static readonly AppTheme Theme = ThemePreference.Load(ThemePreference.App, AppTheme.Midnight);
		public static readonly AppPalette Palette = AppPalette.Of(Theme);
		public static readonly Color Canvas = Palette.Canvas;
		public static readonly Color Surface = Palette.Surface;
		public static readonly Color Input = Palette.Input;
		public static readonly Color AlternateSurface = Palette.AlternateSurface;
		public static readonly Color Ink = Palette.Ink;
		public static readonly Color Muted = Palette.Muted;
		public static readonly Color Border = Palette.Border;
		public static readonly Color Accent = Palette.Accent;
		public static readonly Color Selected = Palette.Selected;
		public static readonly Color Primary = Palette.Primary;
		public static readonly Color PrimaryHover = Palette.PrimaryHover;
		public static readonly Color PrimaryPressed = Palette.PrimaryPressed;
		public static readonly Color OnPrimary = Palette.OnPrimary;
		public static readonly Color Danger = Palette.Danger;
		public static readonly Color Success = Palette.Success;
		public static readonly Font Body = new("Segoe UI", 11F);
		public static readonly Font Small = new("Segoe UI", 10F);
		public static readonly Font Heading = new("Segoe UI Semibold", 21F);
		public static readonly Font Section = new("Segoe UI Semibold", 13F);
		public static readonly Font CardText = new("Segoe UI", 24F);
		public static readonly Font CardMessage = new("Segoe UI", 14F);

		public static void StyleForm(Form form)
		{
			form.Font = Body;
			form.BackColor = Canvas;
			form.ForeColor = Ink;
			form.Load += (_, _) => FitToWorkingArea(form);
			form.DpiChanged += OnFormDpiChanged;
		}

		public static void StyleToolTip(ToolTip toolTip)
		{
			toolTip.OwnerDraw = true;
			toolTip.BackColor = Surface;
			toolTip.ForeColor = Ink;
			toolTip.Draw += DrawToolTip;
		}

		private static void DrawToolTip(object sender, DrawToolTipEventArgs e)
		{
			e.DrawBackground();
			e.DrawBorder();
			e.DrawText(TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
		}

		internal static void DrawCheck(Graphics graphics, Rectangle area, bool isChecked, bool enabled)
		{
			var color = isChecked && enabled
				? Accent
				: Muted;
			using var border = new Pen(color);
			graphics.DrawRectangle(border, area);
			if (!isChecked) return;

			using var check = new Pen(color, Math.Max(1f, area.Width / 7f));
			graphics.DrawLines(check, [
				new PointF(area.Left + area.Width * 0.22f, area.Top + area.Height * 0.50f),
				new PointF(area.Left + area.Width * 0.45f, area.Top + area.Height * 0.75f),
				new PointF(area.Left + area.Width * 0.82f, area.Top + area.Height * 0.23f)
			]);
		}

		private static void OnFormDpiChanged(object sender, DpiChangedEventArgs args)
		{
			if (sender is not Form form || args.Cancel) return;

			form.BeginInvoke(new Action(() => FitToWorkingArea(form)));
		}

		public static void SetMinimumSize(Form form, Size logicalSize)
		{
			form.MinimumSize = logicalSize;
			form.DpiChanged += UpdateMinimumSize;

			void UpdateMinimumSize(object sender, DpiChangedEventArgs args)
			{
				if (args.Cancel) return;

				form.MinimumSize = new Size(
					logicalSize.Width * args.DeviceDpiNew / 96,
					logicalSize.Height * args.DeviceDpiNew / 96
				);
			}
		}

		private static void FitToWorkingArea(Form form)
		{
			if (form.IsDisposed) return;

			var area = Screen.FromControl(form).WorkingArea;
			if (!area.IntersectsWith(form.Bounds)) return;

			var size = new Size(Math.Min(form.Width, area.Width), Math.Min(form.Height, area.Height));
			if (size == form.Size) return;

			form.Size = size;
			form.Location = new Point(
				Math.Max(area.Left, Math.Min(form.Left, area.Right - form.Width)),
				Math.Max(area.Top, Math.Min(form.Top, area.Bottom - form.Height))
			);
		}

		public static void StyleControls(Control root, IReadOnlyCollection<Button> primary = null, IReadOnlyCollection<Button> danger = null)
		{
			foreach (Control control in root.Controls)
			{
				if (control is Button button && control is not NavigationButton)
				{
					StyleButton(button, primary?.Contains(button) == true, danger?.Contains(button) == true);
				}
				else if (control is TextBox textBox)
				{
					// Flashcard text boxes own their paper and ink colours.
					if (textBox is not TrainingTextBox)
					{
						textBox.BackColor = Input;
						textBox.ForeColor = Ink;
					}

					textBox.BorderStyle = textBox is TrainingTextBox
						? BorderStyle.None
						: BorderStyle.FixedSingle;
				}
				else if (control is ComboBox combo)
				{
					combo.FlatStyle = FlatStyle.Flat;
					combo.BackColor = Input;
					combo.ForeColor = Ink;
					combo.DrawMode = DrawMode.OwnerDrawFixed;
					combo.ItemHeight = combo.Font.Height + 4;
					combo.DrawItem += DrawComboItem;
				}
				else if (control is ListBox list)
				{
					list.BorderStyle = BorderStyle.FixedSingle;
					list.BackColor = Input;
					list.ForeColor = Ink;
				}
				else if (control is DataGridView grid)
				{
					StyleGrid(grid);
				}
				else if (control is CheckBox checkBox)
				{
					checkBox.ForeColor = Ink;
					checkBox.FlatStyle = FlatStyle.Flat;
					checkBox.FlatAppearance.BorderColor = Border;
					checkBox.FlatAppearance.CheckedBackColor = Selected;
				}
				else if (control is DateTimePicker datePicker)
				{
					datePicker.BackColor = Input;
					datePicker.ForeColor = Ink;
					datePicker.CalendarMonthBackground = Input;
					datePicker.CalendarForeColor = Ink;
					datePicker.CalendarTitleBackColor = Primary;
					datePicker.CalendarTitleForeColor = Ink;
					datePicker.CalendarTrailingForeColor = Muted;
				}

				StyleControls(control, primary, danger);
			}
		}

		private static void DrawComboItem(object sender, DrawItemEventArgs e)
		{
			if (sender is not ComboBox combo || e.Bounds.IsEmpty) return;

			var selected = (e.State & DrawItemState.Selected) != 0 && (e.State & DrawItemState.ComboBoxEdit) == 0;
			var background = selected
				? Selected
				: Input;
			var foreground = combo.Enabled
				? Ink
				: Muted;

			using var brush = new SolidBrush(background);
			e.Graphics.FillRectangle(brush, e.Bounds);
			var text = e.Index >= 0
				? combo.GetItemText(combo.Items[e.Index])
				: combo.Text;
			var area = Rectangle.Inflate(e.Bounds, -3, 0);
			TextRenderer.DrawText(e.Graphics, text, combo.Font, area, foreground,
				TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
		}

		public static void StyleButton(Button button, bool primary = false, bool danger = false)
		{
			button.FlatStyle = FlatStyle.Flat;
			button.UseVisualStyleBackColor = false;
			button.FlatAppearance.BorderSize = 1;
			button.Cursor = Cursors.Hand;

			button.FlatAppearance.MouseOverBackColor = primary
				? PrimaryHover
				: AlternateSurface;
			button.FlatAppearance.MouseDownBackColor = primary
				? PrimaryPressed
				: Selected;
			button.EnabledChanged += UpdateColors;
			UpdateColors(button, EventArgs.Empty);

			void UpdateColors(object sender, EventArgs args)
			{
				if (!button.Enabled)
				{
					button.BackColor = Canvas;
					button.ForeColor = Muted;
					button.FlatAppearance.BorderColor = Border;
					return;
				}

				button.BackColor = primary
					? Primary
					: Surface;
				button.FlatAppearance.BorderColor = primary
					? PrimaryHover
					: Border;

				button.ForeColor = danger
					? Danger
					: primary ? OnPrimary : Ink;
			}
		}

		private static void StyleGrid(DataGridView grid)
		{
			grid.BackgroundColor = Surface;
			grid.BorderStyle = BorderStyle.None;
			grid.GridColor = Border;
			grid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
			grid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
			grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
			grid.EnableHeadersVisualStyles = false;
			grid.ColumnHeadersDefaultCellStyle.BackColor = Canvas;
			grid.ColumnHeadersDefaultCellStyle.ForeColor = Muted;
			grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = Canvas;
			grid.ColumnHeadersDefaultCellStyle.SelectionForeColor = Ink;
			grid.ColumnHeadersDefaultCellStyle.Padding = new Padding(6, 8, 6, 8);
			grid.DefaultCellStyle.BackColor = Surface;
			grid.DefaultCellStyle.ForeColor = Ink;
			grid.DefaultCellStyle.SelectionBackColor = Selected;
			grid.DefaultCellStyle.SelectionForeColor = Ink;
			grid.DefaultCellStyle.Padding = new Padding(6, 7, 6, 7);
			grid.AlternatingRowsDefaultCellStyle.BackColor = AlternateSurface;
		}
	}

	internal sealed class PageTabs : TabControl
	{
		protected override void WndProc(ref Message message)
		{
			const int adjustRect = 0x1328;
			if (message.Msg == adjustRect)
			{
				message.Result = (IntPtr)1;
				return;
			}

			base.WndProc(ref message);
		}
	}

	internal sealed class DarkButton : Button
	{
		[System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
		internal bool RoundedStyle { get; set; }

		private static readonly Font ShortcutFont = new("Segoe UI", 7.5F);
		private string _shortcut = string.Empty;

		// The hotkey that presses this button, printed under its caption.
		[System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
		internal string Shortcut
		{
			get => _shortcut;
			set
			{
				if (_shortcut == value) return;

				_shortcut = value;
				Invalidate();
			}
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			var area = ClientRectangle;
			if (area.IsEmpty) return;

			var background = BackColor;
			if (Enabled && area.Contains(PointToClient(Cursor.Position)))
			{
				background = Capture && (MouseButtons & MouseButtons.Left) != 0
					? FlatAppearance.MouseDownBackColor
					: FlatAppearance.MouseOverBackColor;
			}

			if (RoundedStyle)
			{
				var parentColor = Parent?.BackColor ?? UiTheme.Canvas;
				e.Graphics.Clear(parentColor.A == 0 ? CardStyle.Palette.WordPaper : parentColor);
				e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
				DeckArtwork.FillRounded(e.Graphics, Rectangle.Inflate(area, -1, -1), 8, background);
			}
			else
			{
				e.Graphics.Clear(background);
			}
			var border = Focused && ShowFocusCues
				? UiTheme.Accent
				: FlatAppearance.BorderColor;
			using var pen = new Pen(border);
			if (RoundedStyle)
			{
				using var path = DeckVisuals.Rounded(Rectangle.Inflate(area, -1, -1), 8);
				e.Graphics.DrawPath(pen, path);
			}
			else
			{
				e.Graphics.DrawRectangle(pen, 0, 0, area.Width - 1, area.Height - 1);
			}

			var color = Enabled
				? ForeColor
				: UiTheme.Muted;
			var textArea = Rectangle.FromLTRB(Padding.Left + 2, Padding.Top, Width - Padding.Right - 2, Height - Padding.Bottom);
			if (_shortcut.Length > 0)
			{
				var keyHeight = TextRenderer.MeasureText(e.Graphics, _shortcut, ShortcutFont).Height;
				var keyArea = new Rectangle(textArea.Left, textArea.Bottom - keyHeight - 1, textArea.Width, keyHeight);
				var keyColor = Color.FromArgb((color.R * 2 + background.R) / 3, (color.G * 2 + background.G) / 3, (color.B * 2 + background.B) / 3);
				TextRenderer.DrawText(e.Graphics, _shortcut, ShortcutFont, keyArea, keyColor,
					TextFormatFlags.HorizontalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
				textArea.Height -= keyHeight - 3;
			}

			TextRenderer.DrawText(e.Graphics, Text, Font, textArea, color,
				TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
		}
	}

	internal sealed class NavigationButton : Button
	{
		private static readonly Font IconFont = new("Segoe MDL2 Assets", 13F);
		private readonly string _icon;

		public NavigationButton(string caption, string icon)
		{
			_icon = icon;
			Text = caption;
			AccessibleName = caption;
			Height = 46;
			FlatStyle = FlatStyle.Flat;
			FlatAppearance.BorderSize = 0;
			FlatAppearance.MouseOverBackColor = UiTheme.Canvas;
			FlatAppearance.MouseDownBackColor = UiTheme.Selected;
			TextAlign = ContentAlignment.MiddleLeft;
			Padding = new Padding(34, 0, 0, 0);
			Cursor = Cursors.Hand;
			UseVisualStyleBackColor = false;
			SetSelected(false);
		}

		public void SetSelected(bool selected)
		{
			BackColor = selected
				? UiTheme.Selected
				: UiTheme.Surface;
			ForeColor = selected
				? UiTheme.Accent
				: UiTheme.Muted;
			Invalidate();
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			var background = BackColor;
			if (Enabled && background != UiTheme.Selected && ClientRectangle.Contains(PointToClient(Cursor.Position)))
			{
				background = UiTheme.AlternateSurface;
			}

			e.Graphics.Clear(background);
			var color = Enabled
				? ForeColor
				: UiTheme.Muted;
			var area = new Rectangle(0, 0, Padding.Left, Height);
			TextRenderer.DrawText(e.Graphics, _icon, IconFont, area, color, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
			var textArea = Rectangle.FromLTRB(Padding.Left, 0, Width, Height);
			TextRenderer.DrawText(e.Graphics, Text, Font, textArea, color,
				TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
			if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(e.Graphics, Rectangle.Inflate(ClientRectangle, -2, -2), color, background);
		}
	}

	internal sealed class DarkCheckBox : CheckBox
	{
		protected override void OnPaint(PaintEventArgs e)
		{
			var background = BackColor;
			e.Graphics.Clear(background);
			var size = Math.Min(13 * DeviceDpi / 96, Height - 4);
			if (size <= 0) return;

			var check = new Rectangle(2, (Height - size) / 2, size, size);
			UiTheme.DrawCheck(e.Graphics, check, Checked, Enabled);
			var area = Rectangle.FromLTRB(check.Right + 5, 0, Width, Height);
			var color = Enabled
				? UiTheme.Ink
				: UiTheme.Muted;
			TextRenderer.DrawText(e.Graphics, Text, Font, area, color,
				TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
			if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(e.Graphics, ClientRectangle, color, background);
		}
	}
}


