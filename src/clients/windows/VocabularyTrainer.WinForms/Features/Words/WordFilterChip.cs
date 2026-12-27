using System.Drawing.Drawing2D;
using VocabularyTrainer.WinForms.Styling;

namespace VocabularyTrainer.WinForms.Features.Words
{
	internal sealed class WordFilterChip : Button
	{
		public WordFilterChip()
		{
			FlatStyle = FlatStyle.Flat;
			FlatAppearance.BorderSize = 0;
			Padding = new Padding(12, 0, 12, 0);
			Cursor = Cursors.Hand;
			UseVisualStyleBackColor = false;
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
			var bounds = Rectangle.Inflate(ClientRectangle, -1, -2);
			if (bounds.Width < 2 || bounds.Height < 2) return;

			var radius = Math.Min(bounds.Height, 24 * DeviceDpi / 96);
			using var path = new GraphicsPath();
			path.AddArc(bounds.Left, bounds.Top, radius, radius, 90, 180);
			path.AddArc(bounds.Right - radius, bounds.Top, radius, radius, 270, 180);
			path.CloseFigure();
			var hovered = ClientRectangle.Contains(PointToClient(Cursor.Position));
			using var fill = new SolidBrush(hovered ? UiTheme.Selected : UiTheme.AlternateSurface);
			using var border = new Pen(Focused && ShowFocusCues ? UiTheme.Accent : UiTheme.Border);
			e.Graphics.FillPath(fill, path);
			e.Graphics.DrawPath(border, path);
			TextRenderer.DrawText(e.Graphics, Text, Font, ClientRectangle, UiTheme.Ink,
				TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
		}
	}
}
