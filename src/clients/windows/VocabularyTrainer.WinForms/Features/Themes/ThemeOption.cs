using System.Drawing.Drawing2D;
using VocabularyTrainer.WinForms.Styling;

namespace VocabularyTrainer.WinForms.Features.Themes
{
	internal abstract class ThemeOption : RadioButton
	{
		protected ThemeOption(string caption)
		{
			Text = caption;
			AccessibleName = caption;
			Cursor = Cursors.Hand;
			AutoSize = false;
			SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
		}

		protected abstract void DrawPreview(Graphics graphics, RectangleF area, float scale);

		protected override void OnPaint(PaintEventArgs e)
		{
			var scale = DeviceDpi / 96f;
			var graphics = e.Graphics;
			graphics.Clear(UiTheme.Canvas);
			graphics.SmoothingMode = SmoothingMode.AntiAlias;

			var frame = RectangleF.Inflate(ClientRectangle, -2 * scale, -2 * scale);
			using (var path = DeckVisuals.Rounded(frame, 12 * scale))
			{
				using var fill = new SolidBrush(UiTheme.Surface);
				using var outline = new Pen(Checked ? UiTheme.Accent : UiTheme.Border, (Checked ? 2.5f : 1) * scale);
				graphics.FillPath(fill, path);
				graphics.DrawPath(outline, path);
			}

			DrawPreview(graphics, new RectangleF(12 * scale, 12 * scale, Width - 24 * scale, Height - 52 * scale), scale);

			var caption = Rectangle.FromLTRB(0, (int)(Height - 36 * scale), Width, (int)(Height - 6 * scale));
			var text = Checked
				? $"✓ {Text}"
				: Text;
			TextRenderer.DrawText(graphics, text, Font, caption, Checked ? UiTheme.Accent : UiTheme.Ink,
				TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
			if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(graphics, Rectangle.Inflate(ClientRectangle, -5, -5));
		}
	}
}
