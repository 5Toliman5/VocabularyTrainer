using System.Drawing.Drawing2D;

namespace VocabularyTrainer.WinForms.Styling
{
	internal sealed class DeckColors
	{
		private readonly Dictionary<int, Color> _assigned = [];
		public static readonly Color Default = Color.FromArgb(56, 83, 145);

		public void Reset() => _assigned.Clear();

		public void SetServerColor(int id, int rgb)
		{
			_assigned[id] = Color.FromArgb(255, (rgb >> 16) & 255, (rgb >> 8) & 255, rgb & 255);
		}

		public Color Get(int id)
		{
			return _assigned.TryGetValue(id, out var color)
				? color
				: Default;
		}

	}

	internal static class DeckArtwork
	{
		private static readonly Color PaperShade = Color.FromArgb(150, 122, 82);
		private static readonly Color AgedTone = Color.FromArgb(112, 72, 30);
		private static readonly Color WordFrame = Color.FromArgb(150, 56, 46);
		private static readonly Color TranslationFrame = Color.FromArgb(48, 74, 108);

		public static Color Blend(Color from, Color to, float amount)
		{
			return Color.FromArgb(
				(int)(from.R + (to.R - from.R) * amount),
				(int)(from.G + (to.G - from.G) * amount),
				(int)(from.B + (to.B - from.B) * amount)
			);
		}

		public static float StackDepth(int count, float scale)
		{
			var depth = Math.Min(Math.Max(0, count - 1), 24) * 1.1f;
			var excess = Math.Max(0, count - 25);
			return (depth + 18 * (1 - MathF.Exp(-excess / 40f))) * scale;
		}

		public static void DrawBack(Graphics graphics, RectangleF area, Color color, float scale)
		{
			DeckVisuals.Paper(graphics, area, color, 7 * scale);
		}

		// The text boxes are flat rectangles laid over the card, so the centre must stay exactly
		// the paper colour: all ageing and ornament is confined to the margins around them.
		public static void DrawAgedPaper(Graphics graphics, RectangleF area, Color paper, bool translation, float scale)
		{
			if (area.Width < 2 || area.Height < 2) return;

			using var path = Rounded(area, 9 * scale);
			var state = graphics.Save();
			graphics.SetClip(path, CombineMode.Intersect);
			using (var fill = new SolidBrush(paper)) graphics.FillRectangle(fill, area);

			for (var step = 0; step < 11; step++)
			{
				var inset = area;
				inset.Inflate(-step * scale, -step * scale);
				using var ring = Rounded(inset, Math.Max(2, 9 - step) * scale);
				using var wear = new Pen(Color.FromArgb((11 - step) * (11 - step) * 5 / 4, AgedTone), 1.5f * scale);
				graphics.DrawPath(wear, ring);
			}

			DrawSpecks(graphics, area, scale);
			DrawWear(graphics, area, scale);
			graphics.Restore(state);

			var frameColor = translation
				? TranslationFrame
				: WordFrame;
			DrawFrame(graphics, area, 5 * scale, 6 * scale, Color.FromArgb(175, frameColor), 1.4f * scale);
			DrawFrame(graphics, area, 8.5f * scale, 4 * scale, Color.FromArgb(95, frameColor), 0.8f * scale);

			using var rim = new Pen(PaperShade, 1.2f * scale);
			graphics.DrawPath(rim, path);
		}

		private static void DrawWear(Graphics graphics, RectangleF area, float scale)
		{
			// Thumbed corners darken and crack first.
			var corners = new[]
			{
				(new PointF(area.Left, area.Top), 1f, 1f),
				(new PointF(area.Right, area.Top), -1f, 1f),
				(new PointF(area.Right, area.Bottom), -1f, -1f),
				(new PointF(area.Left, area.Bottom), 1f, -1f)
			};
			using var crease = new Pen(Color.FromArgb(85, AgedTone), 0.9f * scale);
			using var highlight = new Pen(Color.FromArgb(110, Color.White), 0.8f * scale);
			foreach (var (corner, dx, dy) in corners)
			{
				for (var ring = 4; ring >= 1; ring--)
				{
					var radius = ring * 6 * scale;
					using var grime = new SolidBrush(Color.FromArgb(22, AgedTone));
					graphics.FillEllipse(grime, corner.X - radius, corner.Y - radius, radius * 2, radius * 2);
				}

				var from = new PointF(corner.X + dx * 24 * scale, corner.Y);
				var to = new PointF(corner.X, corner.Y + dy * 15 * scale);
				graphics.DrawLine(crease, from, to);
				graphics.DrawLine(highlight, from.X + dx * scale, from.Y + dy * scale, to.X + dx * scale, to.Y + dy * scale);
			}
		}

		private static void DrawFrame(Graphics graphics, RectangleF area, float inset, float radius, Color color, float width)
		{
			area.Inflate(-inset, -inset);
			using var path = Rounded(area, radius);
			using var pen = new Pen(color, width);
			graphics.DrawPath(pen, path);
		}

		private static void DrawSpecks(Graphics graphics, RectangleF area, float scale)
		{
			// A fixed seed keeps the stains in place across repaints and animation frames.
			var random = new Random(1887);
			var margin = 11 * scale;
			for (var index = 0; index < 480; index++)
			{
				var along = (float)random.NextDouble();
				var depth = (float)random.NextDouble() * margin;
				var size = (0.6f + MathF.Pow((float)random.NextDouble(), 4) * 3.6f) * scale;
				var side = index % 4;
				var x = side < 2
					? area.Left + along * area.Width
					: side == 2
						? area.Left + depth
						: area.Right - depth - size;
				var y = side >= 2
					? area.Top + along * area.Height
					: side == 0
						? area.Top + depth
						: area.Bottom - depth - size;
				using var stain = new SolidBrush(Color.FromArgb(random.Next(45, 130), AgedTone));
				graphics.FillEllipse(stain, x, y, size, size);
			}
		}

		public static void FillRounded(Graphics graphics, RectangleF area, float radius, Color color)
		{
			using var path = Rounded(area, radius);
			using var brush = new SolidBrush(color);
			graphics.FillPath(brush, path);
		}

		private static GraphicsPath Rounded(RectangleF area, float radius)
		{
			var diameter = Math.Min(radius * 2, Math.Min(area.Width, area.Height));
			var path = new GraphicsPath();
			if (diameter <= 0) return path;

			path.AddArc(area.Left, area.Top, diameter, diameter, 180, 90);
			path.AddArc(area.Right - diameter, area.Top, diameter, diameter, 270, 90);
			path.AddArc(area.Right - diameter, area.Bottom - diameter, diameter, diameter, 0, 90);
			path.AddArc(area.Left, area.Bottom - diameter, diameter, diameter, 90, 90);
			path.CloseFigure();
			return path;
		}
	}
}
