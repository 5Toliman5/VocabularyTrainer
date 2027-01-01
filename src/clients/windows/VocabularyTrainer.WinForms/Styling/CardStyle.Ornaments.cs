using System.Drawing.Drawing2D;

namespace VocabularyTrainer.WinForms.Styling
{
	// Like the other themes, these keep the centre flat and decorate only the margin.
	internal static partial class CardStyle
	{
		// A cyanotype drafting sheet: grid in the margin, dashed cut line, registration marks.
		private static void DrawBlueprint(Graphics graphics, RectangleF area, Color paper, float radius, float scale)
		{
			if (area.Width < 24 * scale || area.Height < 24 * scale) return;

			using var path = DeckVisuals.Rounded(area, radius);
			using (var fill = new SolidBrush(paper)) graphics.FillPath(fill, path);

			var inner = RectangleF.Inflate(area, -10 * scale, -10 * scale);
			var state = graphics.Save();
			graphics.SetClip(path, CombineMode.Intersect);
			graphics.SetClip(inner, CombineMode.Exclude);
			using (var grid = new Pen(Color.FromArgb(75, Color.White), scale))
			{
				for (var x = area.Left; x < area.Right; x += 8 * scale) graphics.DrawLine(grid, x, area.Top, x, area.Bottom);
				for (var y = area.Top; y < area.Bottom; y += 8 * scale) graphics.DrawLine(grid, area.Left, y, area.Right, y);
			}

			graphics.Restore(state);

			using (var cut = new Pen(Color.FromArgb(200, Color.White), scale) { DashStyle = DashStyle.Dash })
			{
				graphics.DrawRectangle(cut, inner.X, inner.Y, inner.Width, inner.Height);
			}

			using var mark = new Pen(Color.White, 1.2f * scale);
			var size = 4 * scale;
			foreach (var center in Corners(inner))
			{
				graphics.DrawEllipse(mark, center.X - size, center.Y - size, size * 2, size * 2);
				graphics.DrawLine(mark, center.X - size * 1.8f, center.Y, center.X + size * 1.8f, center.Y);
				graphics.DrawLine(mark, center.X, center.Y - size * 1.8f, center.X, center.Y + size * 1.8f);
			}

			using var rim = new Pen(Color.FromArgb(150, 192, 234), 1.3f * scale);
			graphics.DrawPath(rim, path);
		}

		// A casino court card: gilded band, double gold frame and jewelled corners.
		private static void DrawRoyal(Graphics graphics, RectangleF area, Color paper, float radius, float scale)
		{
			if (area.Width < 24 * scale || area.Height < 24 * scale) return;

			using var path = DeckVisuals.Rounded(area, radius);
			using (var fill = new SolidBrush(paper)) graphics.FillPath(fill, path);

			using var gold = Gold(area);
			using (var band = new Pen(gold, 3.5f * scale))
			using (var bandPath = DeckVisuals.Rounded(RectangleF.Inflate(area, -2 * scale, -2 * scale), radius))
			{
				graphics.DrawPath(band, bandPath);
			}

			var inner = RectangleF.Inflate(area, -9 * scale, -9 * scale);
			using (var line = new Pen(gold, 1.2f * scale))
			using (var innerPath = DeckVisuals.Rounded(inner, 7 * scale))
			{
				graphics.DrawPath(line, innerPath);
			}

			using (var dot = new SolidBrush(Color.FromArgb(190, 222, 182, 100)))
			{
				for (var x = inner.Left + 14 * scale; x < inner.Right - 12 * scale; x += 10 * scale)
				{
					graphics.FillEllipse(dot, x, area.Top + 5 * scale, 2 * scale, 2 * scale);
					graphics.FillEllipse(dot, x, area.Bottom - 7 * scale, 2 * scale, 2 * scale);
				}
			}

			using var jewel = new SolidBrush(Color.FromArgb(214, 62, 86));
			using var setting = new Pen(gold, 1.6f * scale);
			var size = 4.5f * scale;
			foreach (var center in Corners(inner))
			{
				graphics.FillEllipse(jewel, center.X - size, center.Y - size, size * 2, size * 2);
				graphics.DrawEllipse(setting, center.X - size, center.Y - size, size * 2, size * 2);
			}
		}

		private static PointF[] Corners(RectangleF area) =>
		[
			new(area.Left, area.Top),
			new(area.Right, area.Top),
			new(area.Right, area.Bottom),
			new(area.Left, area.Bottom)
		];

		private static LinearGradientBrush Gold(RectangleF area) => new(area, Color.White, Color.Black, 30f)
		{
			InterpolationColors = new ColorBlend
			{
				Positions = [0f, .25f, .5f, .75f, 1f],
				Colors =
				[
					Color.FromArgb(252, 230, 160), Color.FromArgb(160, 116, 44), Color.FromArgb(246, 214, 132),
					Color.FromArgb(152, 108, 40), Color.FromArgb(238, 204, 120)
				]
			}
		};
	}
}
