using System.Drawing.Drawing2D;
using VocabularyTrainer.WinForms.Styling;

namespace VocabularyTrainer.WinForms.Features.Themes
{
	// A radio button drawn as a miniature of the whole window.
	internal sealed class AppThemeOption : ThemeOption
	{
		public AppTheme Theme { get; }

		public AppThemeOption(AppTheme theme, string caption) : base(caption) => Theme = theme;

		protected override void DrawPreview(Graphics graphics, RectangleF area, float scale)
		{
			var palette = AppPalette.Of(Theme);
			using var canvas = new SolidBrush(palette.Canvas);
			using var surface = new SolidBrush(palette.Surface);
			using var ink = new SolidBrush(palette.Ink);
			using var muted = new SolidBrush(palette.Muted);
			using var accent = new SolidBrush(palette.Accent);
			using var primary = new SolidBrush(palette.Primary);
			using var table = new LinearGradientBrush(area, palette.TableTop, palette.TableBottom, 90f);
			using var border = new Pen(palette.Border, scale);

			graphics.FillRectangle(canvas, area);
			var side = area.Width * .24f;
			graphics.FillRectangle(surface, area.X, area.Y, side, area.Height);
			for (var index = 0; index < 4; index++)
			{
				graphics.FillRectangle(index == 0 ? accent : muted, area.X + 6 * scale, area.Y + (9 + index * 11) * scale, side - 12 * scale, 3 * scale);
			}

			var left = area.X + side + 8 * scale;
			var width = area.Right - left - 8 * scale;
			graphics.FillRectangle(ink, left, area.Y + 8 * scale, width * .45f, 5 * scale);
			graphics.FillRectangle(table, left, area.Y + 20 * scale, width, area.Height - 44 * scale);
			graphics.FillRectangle(primary, left + width * .3f, area.Bottom - 18 * scale, width * .4f, 10 * scale);
			graphics.DrawRectangle(border, area.X, area.Y, area.Width, area.Height);
		}
	}
}
