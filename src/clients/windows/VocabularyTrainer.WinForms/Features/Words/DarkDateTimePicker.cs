using System.Runtime.InteropServices;
using VocabularyTrainer.WinForms.Styling;

namespace VocabularyTrainer.WinForms.Features.Words
{
	internal sealed class DarkDateTimePicker : DateTimePicker
	{
		private const int GetMonthCalendar = 0x1008;
		private const int SetMonthCalendarColor = 0x100A;

		public DarkDateTimePicker()
		{
			SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
			SetStyle(ControlStyles.ApplyThemingImplicitly, false);
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			var area = ClientRectangle;
			if (area.Width <= 0 || area.Height <= 0) return;

			var graphics = e.Graphics;
			graphics.Clear(UiTheme.Input);
			using var border = new Pen(Focused ? UiTheme.Accent : UiTheme.Border);
			graphics.DrawRectangle(border, 0, 0, area.Width - 1, area.Height - 1);

			var checkSize = Math.Min(Pixels(13), area.Height - 4);
			var check = new Rectangle(Pixels(5), (area.Height - checkSize) / 2, checkSize, checkSize);
			if (ShowCheckBox) UiTheme.DrawCheck(graphics, check, Checked, Enabled);

			var arrowWidth = Pixels(22);
			var arrowArea = new Rectangle(area.Width - arrowWidth, 1, arrowWidth - 1, area.Height - 2);
			using var arrowBackground = new SolidBrush(UiTheme.Surface);
			graphics.FillRectangle(arrowBackground, arrowArea);

			using var arrow = new Pen(UiTheme.Muted, Math.Max(1, Pixels(1)));
			var center = new Point(arrowArea.Left + arrowArea.Width / 2, arrowArea.Top + arrowArea.Height / 2);
			graphics.DrawLines(arrow, [
				new Point(center.X - Pixels(4), center.Y - Pixels(2)),
				new Point(center.X, center.Y + Pixels(2)),
				new Point(center.X + Pixels(4), center.Y - Pixels(2))
			]);

			var textLeft = ShowCheckBox
				? check.Right + Pixels(5)
				: Pixels(5);
			var textArea = Rectangle.FromLTRB(textLeft, 0, arrowArea.Left, area.Height);
			var color = Enabled && (!ShowCheckBox || Checked)
				? UiTheme.Ink
				: UiTheme.Muted;
			TextRenderer.DrawText(graphics, Text, Font, textArea, color,
				TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
		}

		protected override void OnValueChanged(EventArgs eventargs)
		{
			base.OnValueChanged(eventargs);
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

		protected override void OnDropDown(EventArgs eventargs)
		{
			base.OnDropDown(eventargs);
			var calendar = SendMessage(Handle, GetMonthCalendar, IntPtr.Zero, IntPtr.Zero);
			if (calendar == IntPtr.Zero) return;

			// The classic month calendar honors its configured colors without the system theme renderer.
			SetWindowTheme(calendar, string.Empty, string.Empty);
			SetCalendarColor(calendar, 0, UiTheme.Surface);
			SetCalendarColor(calendar, 1, UiTheme.Ink);
			SetCalendarColor(calendar, 2, UiTheme.Primary);
			SetCalendarColor(calendar, 3, UiTheme.Ink);
			SetCalendarColor(calendar, 4, UiTheme.Input);
			SetCalendarColor(calendar, 5, UiTheme.Muted);
		}

		private static void SetCalendarColor(IntPtr calendar, int part, Color color)
		{
			var colorRef = color.R | color.G << 8 | color.B << 16;
			SendMessage(calendar, SetMonthCalendarColor, (IntPtr)part, (IntPtr)colorRef);
		}

		private int Pixels(int logical) => logical * DeviceDpi / 96;

		[DllImport("user32.dll", EntryPoint = "SendMessageW")]
		private static extern IntPtr SendMessage(IntPtr handle, int message, IntPtr wParam, IntPtr lParam);

		[DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
		private static extern int SetWindowTheme(IntPtr handle, string appName, string idList);
	}
}
