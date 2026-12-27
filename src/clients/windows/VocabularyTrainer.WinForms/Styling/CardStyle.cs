using System.Drawing.Drawing2D;

namespace VocabularyTrainer.WinForms.Styling
{
	internal enum CardTheme
	{
		Old,
		Classic,
		Blueprint,
		Royal
	}

	internal sealed record CardPalette(
		Color WordPaper,
		Color TranslationPaper,
		Color WordInk,
		Color TranslationInk,
		Color Label,
		Color Field,
		Color FieldBorder,
		Color Edge);

	// The single source of card colours, shared by the training card and the new card editor.
	internal static partial class CardStyle
	{
		private static readonly CardPalette Old = new(
			WordPaper: Color.FromArgb(232, 216, 178),
			TranslationPaper: Color.FromArgb(225, 205, 164),
			WordInk: Color.FromArgb(48, 38, 30),
			TranslationInk: Color.FromArgb(122, 36, 30),
			Label: Color.FromArgb(104, 80, 52),
			Field: Color.FromArgb(242, 231, 201),
			FieldBorder: Color.FromArgb(150, 122, 82),
			Edge: Color.FromArgb(150, 122, 82));

		private static readonly CardPalette Classic = new(
			WordPaper: Color.FromArgb(182, 190, 202),
			TranslationPaper: Color.FromArgb(188, 187, 196),
			WordInk: Color.FromArgb(26, 34, 48),
			TranslationInk: Color.FromArgb(104, 58, 8),
			Label: Color.FromArgb(48, 58, 76),
			Field: Color.FromArgb(218, 223, 232),
			FieldBorder: Color.FromArgb(118, 130, 150),
			Edge: Color.FromArgb(132, 142, 160));

		private static readonly Color Silver = Color.FromArgb(250, 252, 255);
		private static readonly Color WordAccent = Color.FromArgb(30, 122, 142);
		private static readonly Color TranslationAccent = Color.FromArgb(160, 108, 34);

		private static readonly CardPalette Blueprint = new(
			WordPaper: Color.FromArgb(27, 76, 134),
			TranslationPaper: Color.FromArgb(20, 62, 112),
			WordInk: Color.FromArgb(238, 246, 255),
			TranslationInk: Color.FromArgb(255, 222, 128),
			Label: Color.FromArgb(196, 222, 248),
			Field: Color.FromArgb(15, 50, 94),
			FieldBorder: Color.FromArgb(126, 178, 228),
			Edge: Color.FromArgb(150, 192, 234));

		private static readonly CardPalette Royal = new(
			WordPaper: Color.FromArgb(98, 26, 46),
			TranslationPaper: Color.FromArgb(56, 30, 86),
			WordInk: Color.FromArgb(252, 234, 192),
			TranslationInk: Color.FromArgb(255, 212, 128),
			Label: Color.FromArgb(236, 204, 142),
			Field: Color.FromArgb(62, 16, 34),
			FieldBorder: Color.FromArgb(186, 146, 74),
			Edge: Color.FromArgb(214, 172, 92));

		public static CardTheme Theme { get; set; } = CardTheme.Old;

		public static CardPalette Palette => PaletteOf(Theme);

		public static CardPalette PaletteOf(CardTheme theme) => theme switch
		{
			CardTheme.Classic => Classic,
			CardTheme.Blueprint => Blueprint,
			CardTheme.Royal => Royal,
			_ => Old
		};

		public static void Draw(Graphics graphics, RectangleF area, bool translation, float radius, float scale) =>
			Draw(graphics, area, Theme, translation, radius, scale);

		public static void Draw(Graphics graphics, RectangleF area, CardTheme theme, bool translation, float radius, float scale)
		{
			var palette = PaletteOf(theme);
			var paper = translation
				? palette.TranslationPaper
				: palette.WordPaper;

			if (theme == CardTheme.Blueprint)
			{
				DrawBlueprint(graphics, area, paper, radius, scale);
				return;
			}

			if (theme == CardTheme.Royal)
			{
				DrawRoyal(graphics, area, paper, radius, scale);
				return;
			}

			if (theme == CardTheme.Classic)
			{
				var accent = translation
					? TranslationAccent
					: WordAccent;
				DrawClassic(graphics, area, paper, accent, radius, scale);
				return;
			}

			DeckArtwork.DrawAgedPaper(graphics, area, paper, translation, scale);
		}

		// Alternating light and dark stops read as brushed, polished silver.
		private static LinearGradientBrush Metal(RectangleF area) => new(area, Color.White, Color.Gray, 35f)
		{
			InterpolationColors = new ColorBlend
			{
				Positions = [0f, .18f, .34f, .52f, .68f, .84f, 1f],
				Colors =
				[
					Color.FromArgb(246, 249, 253), Color.FromArgb(142, 153, 171), Color.FromArgb(232, 237, 244),
					Color.FromArgb(160, 170, 188), Color.FromArgb(252, 253, 255), Color.FromArgb(136, 146, 164),
					Color.FromArgb(218, 224, 233)
				]
			}
		};

		// The centre stays flat because the training text boxes are solid rectangles;
		// all ornament lives in the margin around them.
		private static void DrawClassic(Graphics graphics, RectangleF area, Color paper, Color accent, float radius, float scale)
		{
			if (area.Width < 24 * scale || area.Height < 24 * scale) return;

			using var path = DeckVisuals.Rounded(area, radius);
			using (var fill = new SolidBrush(paper)) graphics.FillPath(fill, path);

			var inner = RectangleF.Inflate(area, -9 * scale, -9 * scale);
			using var innerPath = DeckVisuals.Rounded(inner, 6 * scale);

			// Pinstriped band between the edge and the inner frame.
			var state = graphics.Save();
			graphics.SetClip(path, CombineMode.Intersect);
			graphics.SetClip(innerPath, CombineMode.Exclude);
			using (var band = Metal(area)) graphics.FillRectangle(band, area);
			using (var stripe = new Pen(Color.FromArgb(120, Silver), scale))
			{
				for (var x = area.Left - area.Height; x < area.Right; x += 6 * scale)
				{
					graphics.DrawLine(stripe, x, area.Bottom, x + area.Height, area.Top);
				}
			}

			graphics.Restore(state);

			using (var frame = new Pen(Color.FromArgb(190, accent), 1.5f * scale)) graphics.DrawPath(frame, innerPath);
			using (var rim = new Pen(Color.FromArgb(132, 142, 160), 1.3f * scale)) graphics.DrawPath(rim, path);

			using var diamond = new SolidBrush(accent);
			using var border = new Pen(Silver, scale);
			var size = 5 * scale;
			var offset = 2 * scale;
			foreach (var center in new[]
			{
				new PointF(inner.Left + offset, inner.Top + offset),
				new PointF(inner.Right - offset, inner.Top + offset),
				new PointF(inner.Right - offset, inner.Bottom - offset),
				new PointF(inner.Left + offset, inner.Bottom - offset)
			})
			{
				PointF[] points =
				[
					new(center.X, center.Y - size),
					new(center.X + size, center.Y),
					new(center.X, center.Y + size),
					new(center.X - size, center.Y)
				];
				graphics.FillPolygon(diamond, points);
				graphics.DrawPolygon(border, points);
			}
		}
	}
}
