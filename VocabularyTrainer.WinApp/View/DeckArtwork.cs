using System.Drawing.Drawing2D;

namespace VocabularyTrainer.WinApp.View
{
	internal sealed class DeckColors
	{
		private readonly Dictionary<int, Color> _assigned = [];
		private readonly Color[] _palette = [
			Color.FromArgb(56, 83, 145), Color.FromArgb(43, 111, 104),
			Color.FromArgb(126, 67, 93), Color.FromArgb(123, 92, 48),
			Color.FromArgb(91, 73, 139), Color.FromArgb(52, 104, 141),
			Color.FromArgb(121, 63, 54), Color.FromArgb(86, 108, 57),
			Color.FromArgb(141, 80, 120), Color.FromArgb(55, 119, 133),
			Color.FromArgb(101, 83, 156), Color.FromArgb(142, 100, 77)
		];

		public DeckColors() => Random.Shared.Shuffle(_palette);

		public Color Get(int id)
		{
			if (_assigned.TryGetValue(id, out var color)) return color;

			if (_assigned.Count < _palette.Length)
			{
				color = _palette[_assigned.Count];
			}
			else
			{
				do
				{
					color = Color.FromArgb(Random.Shared.Next(45, 154), Random.Shared.Next(55, 139), Random.Shared.Next(55, 166));
				} while (_assigned.ContainsValue(color));
			}

			_assigned.Add(id, color);
			return color;
		}
	}

	internal static class DeckArtwork
	{
		public static readonly Color WordPaper = Color.FromArgb(44, 58, 72);
		public static readonly Color TranslationPaper = Color.FromArgb(73, 52, 48);
		private static readonly Color PaperEdge = Color.FromArgb(133, 142, 157);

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

		public static void DrawStack(Graphics graphics, RectangleF top, Color color, float scale, bool mixed, int count = 7)
		{
			if (count <= 0)
			{
				DrawEmptySlot(graphics, top, color, scale);
				return;
			}

			var layers = Math.Min(count - 1, 24);
			var depth = StackDepth(count, scale);
			var shadow = top;
			shadow.Offset(4 * scale, depth + 5 * scale);
			FillRounded(graphics, shadow, 8 * scale, Color.FromArgb(115, Color.Black));

			// Offset each sheet slightly so the individual edges remain visible.
			for (var index = layers; index >= 1; index--)
			{
				var layer = top;
				layer.Offset(index * 0.20f * scale, depth * index / layers);
				var layerColor = Blend(color, Color.Black, 0.12f + index * 0.008f);
				if (mixed)
				{
					layerColor = index % 2 == 0
						? Color.FromArgb(50, 93, 88)
						: Color.FromArgb(95, 55, 83);
				}

				FillRounded(graphics, layer, 7 * scale, layerColor);
				using var edge = new Pen(Color.FromArgb(145, PaperEdge), Math.Max(0.7f, scale * 0.85f));
				using var path = Rounded(layer, 7 * scale);
				graphics.DrawPath(edge, path);
			}

			DrawBack(graphics, top, color, scale);
		}

		private static void DrawEmptySlot(Graphics graphics, RectangleF area, Color color, float scale)
		{
			FillRounded(graphics, area, 8 * scale, Color.FromArgb(95, Color.Black));
			using var path = Rounded(area, 8 * scale);
			using var outline = new Pen(Color.FromArgb(135, Blend(color, Color.White, 0.45f)), scale) { DashStyle = DashStyle.Dash };
			graphics.DrawPath(outline, path);
			var inset = area;
			inset.Inflate(-5 * scale, -5 * scale);
			using var inner = Rounded(inset, 5 * scale);
			using var rim = new Pen(Color.FromArgb(38, Color.White), scale);
			graphics.DrawPath(rim, inner);
		}

		public static void DrawBack(Graphics graphics, RectangleF area, Color color, float scale)
		{
			if (area.Width <= 2 || area.Height <= 2) return;

			using var path = Rounded(area, 7 * scale);
			using var gradient = new LinearGradientBrush(area, Blend(color, Color.White, 0.13f), Blend(color, Color.Black, 0.27f), 65f);
			graphics.FillPath(gradient, path);
			using var edge = new Pen(Blend(color, Color.White, 0.38f), Math.Max(0.7f, scale * 0.8f));
			graphics.DrawPath(edge, path);

			var frame = area;
			frame.Inflate(-Math.Min(6 * scale, area.Width * 0.06f), -Math.Min(6 * scale, area.Height * 0.1f));
			if (frame.Width <= 0 || frame.Height <= 0) return;

			using var trim = new Pen(Color.FromArgb(150, Blend(color, Color.White, 0.65f)), Math.Max(0.5f, scale * 0.7f));
			using var framePath = Rounded(frame, 4 * scale);
			graphics.DrawPath(trim, framePath);
			var inset = frame;
			inset.Inflate(-2.2f * scale, -2.2f * scale);
			if (inset.Width <= 0 || inset.Height <= 0) return;

			using var innerPath = Rounded(inset, 3 * scale);
			using var pattern = new HatchBrush(HatchStyle.DiagonalCross, Color.FromArgb(16, Color.White), Color.Transparent);
			graphics.FillPath(pattern, innerPath);
			graphics.DrawPath(trim, innerPath);

			var center = new PointF(area.X + area.Width / 2, area.Y + area.Height / 2);
			var span = Math.Min(area.Height * 0.22f, area.Width * 0.12f);
			var points = new PointF[] { new(center.X, center.Y - span), new(center.X + span, center.Y), new(center.X, center.Y + span), new(center.X - span, center.Y) };
			using var motif = new SolidBrush(Blend(color, Color.Black, 0.18f));
			graphics.FillPolygon(motif, points);
			graphics.DrawPolygon(trim, points);

			var innerSpan = span * 0.55f;
			graphics.DrawPolygon(trim, [new PointF(center.X, center.Y - innerSpan), new PointF(center.X + innerSpan, center.Y), new PointF(center.X, center.Y + innerSpan), new PointF(center.X - innerSpan, center.Y)]);
		}

		public static void DrawPaper(Graphics graphics, RectangleF area, Color color, Color paper, float scale)
		{
			using var face = Rounded(area, 9 * scale);
			using var brush = new SolidBrush(paper);
			graphics.FillPath(brush, face);
			using var texture = new HatchBrush(HatchStyle.Percent05, Color.FromArgb(14, Color.White), Color.Transparent);
			graphics.FillPath(texture, face);
			using var rim = new Pen(Blend(paper, Color.White, 0.22f), Math.Max(0.6f, scale));
			graphics.DrawPath(rim, face);

			var inset = area;
			inset.Inflate(-3 * scale, -3 * scale);
			if (inset.Width <= 0 || inset.Height <= 0) return;

			using var inner = Rounded(inset, 6 * scale);
			using var innerEdge = new Pen(Color.FromArgb(120, Blend(color, Color.White, 0.3f)), Math.Max(0.5f, scale * 0.65f));
			graphics.DrawPath(innerEdge, inner);
			inset.Inflate(-5 * scale, -5 * scale);
			if (inset.Width <= 10 * scale || inset.Height <= 10 * scale) return;

			using var corner = new Pen(Color.FromArgb(140, Blend(paper, Color.White, 0.50f)), scale);
			var length = 11 * scale;
			foreach (var x in new[] { inset.Left, inset.Right })
			foreach (var y in new[] { inset.Top, inset.Bottom })
			{
				var dx = x == inset.Left ? length : -length;
				var dy = y == inset.Top ? length : -length;
				graphics.DrawLines(corner, new PointF[] { new(x, y + dy), new(x, y), new(x + dx, y) });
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
