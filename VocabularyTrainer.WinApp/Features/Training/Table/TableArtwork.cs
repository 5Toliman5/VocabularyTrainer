using System.Drawing.Drawing2D;
using VocabularyTrainer.WinApp.Styling;

namespace VocabularyTrainer.WinApp.Features.Training.Table
{
	internal static class TableArtwork
	{
		public static Bitmap Create(Size size, float scale)
		{
			var bitmap = new Bitmap(size.Width, size.Height);
			using var graphics = Graphics.FromImage(bitmap);
			graphics.SmoothingMode = SmoothingMode.AntiAlias;
			using var baseBrush = new LinearGradientBrush(new Rectangle(Point.Empty, size),
				UiTheme.Palette.TableTop, UiTheme.Palette.TableBottom, 85f);
			graphics.FillRectangle(baseBrush, new Rectangle(Point.Empty, size));

			var random = new Random(742);
			var step = Math.Max(2, 3 * scale);
			for (var y = -step; y < size.Height + step; y += step)
			{
				var offset = random.NextSingle() * 5 * scale;
				var amplitude = (random.NextSingle() - 0.5f) * 7 * scale;
				var alpha = random.Next(5, 23);
				using var pen = new Pen(Color.FromArgb(alpha, random.Next(2) == 0 ? Color.Black : UiTheme.Palette.TableGrain), Math.Max(0.65f, scale * 0.65f));
				graphics.DrawBezier(pen, new PointF(-10, y + offset),
					new PointF(size.Width * 0.30f, y + amplitude),
					new PointF(size.Width * 0.70f, y - amplitude),
					new PointF(size.Width + 10, y + offset));
			}

			using var seam = new Pen(Color.FromArgb(45, Color.Black), scale);
			using var highlight = new Pen(Color.FromArgb(18, UiTheme.Palette.TableGrain), scale);
			for (var y = 62 * scale; y < size.Height; y += 86 * scale)
			{
				graphics.DrawLine(seam, 0, y, size.Width, y);
				graphics.DrawLine(highlight, 0, y + scale, size.Width, y + scale);
			}

			return bitmap;
		}
	}
}
