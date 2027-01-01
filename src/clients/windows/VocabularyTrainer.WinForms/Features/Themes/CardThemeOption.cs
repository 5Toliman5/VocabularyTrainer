using VocabularyTrainer.WinForms.Styling;

namespace VocabularyTrainer.WinForms.Features.Themes
{
	// A radio button drawn as a preview of both card sides.
	internal sealed class CardThemeOption : ThemeOption
	{
		public CardTheme Theme { get; }

		public CardThemeOption(CardTheme theme, string caption) : base(caption) => Theme = theme;

		protected override void DrawPreview(Graphics graphics, RectangleF area, float scale)
		{
			var width = (area.Width - 8 * scale) / 2;
			DrawSide(graphics, new RectangleF(area.X, area.Y, width, area.Height), false, "Aa", scale);
			DrawSide(graphics, new RectangleF(area.Right - width, area.Y, width, area.Height), true, "Яя", scale);
		}

		private void DrawSide(Graphics graphics, RectangleF area, bool translation, string sample, float scale)
		{
			CardStyle.Draw(graphics, area, Theme, translation, 9 * scale, scale);
			var palette = CardStyle.PaletteOf(Theme);
			var ink = translation
				? palette.TranslationInk
				: palette.WordInk;
			TextRenderer.DrawText(graphics, sample, UiTheme.Section, Rectangle.Round(area), ink,
				TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.PreserveGraphicsClipping);
		}
	}
}
