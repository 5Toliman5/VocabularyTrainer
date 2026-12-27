namespace VocabularyTrainer.WinForms.Styling
{
	internal enum AppTheme
	{
		Midnight,
		Daylight,
		Emerald
	}

	internal enum TableMaterial
	{
		Wood,
		Velvet,
		Marble
	}

	internal sealed record AppPalette(
		Color Canvas, Color Surface, Color Input, Color AlternateSurface,
		Color Ink, Color Muted, Color Border, Color Accent, Color Selected,
		Color Primary, Color PrimaryHover, Color PrimaryPressed, Color OnPrimary,
		Color Action, Color ActionBorder, Color Danger, Color Success,
		TableMaterial Table, Color TableTop, Color TableBottom, Color TableGrain, Color TableInk, Color TableDetail)
	{
		private static readonly AppPalette Midnight = new(
			Canvas: Rgb(0x151A22), Surface: Rgb(0x202733), Input: Rgb(0x191F29), AlternateSurface: Rgb(0x242C39),
			Ink: Rgb(0xE0E6EF), Muted: Rgb(0xA9B5C6), Border: Rgb(0x3A4556), Accent: Rgb(0x8FAEFF), Selected: Rgb(0x2D3B5A),
			Primary: Rgb(0x36539D), PrimaryHover: Rgb(0x4162B1), PrimaryPressed: Rgb(0x2B458B), OnPrimary: Rgb(0xF2F5FB),
			Action: Rgb(0x6D7DDB), ActionBorder: Rgb(0x8B97F0), Danger: Rgb(0xF2979C), Success: Rgb(0x87D3AE),
			Table: TableMaterial.Wood, TableTop: Rgb(0x352823), TableBottom: Rgb(0x191617), TableGrain: Rgb(0xCD853F), TableInk: Rgb(0xFFFAEF), TableDetail: Rgb(0xFFEAB8));

		private static readonly AppPalette Daylight = new(
			Canvas: Rgb(0xF3F1EC), Surface: Rgb(0xFFFFFF), Input: Rgb(0xFFFFFF), AlternateSurface: Rgb(0xECE9E2),
			Ink: Rgb(0x222834), Muted: Rgb(0x5E687A), Border: Rgb(0xCFC9BC), Accent: Rgb(0x2F5BC0), Selected: Rgb(0xDCE5FA),
			Primary: Rgb(0x365DBE), PrimaryHover: Rgb(0x446ED0), PrimaryPressed: Rgb(0x2A4CA3), OnPrimary: Rgb(0xFFFFFF),
			Action: Rgb(0x4F63C8), ActionBorder: Rgb(0x3D4FAE), Danger: Rgb(0xB22E3C), Success: Rgb(0x1E7A55),
			Table: TableMaterial.Marble, TableTop: Rgb(0xFFFFFF), TableBottom: Rgb(0xF4F4F2), TableGrain: Rgb(0x8A8F99), TableInk: Rgb(0x222834), TableDetail: Rgb(0x5E687A));

		private static readonly AppPalette Emerald = new(
			Canvas: Rgb(0x0E221C), Surface: Rgb(0x142E25), Input: Rgb(0x0C1E18), AlternateSurface: Rgb(0x1B3A2F),
			Ink: Rgb(0xECE8D6), Muted: Rgb(0xA3BCAA), Border: Rgb(0x3A604E), Accent: Rgb(0xE2BC68), Selected: Rgb(0x2C503A),
			Primary: Rgb(0x1E6E4C), PrimaryHover: Rgb(0x26845C), PrimaryPressed: Rgb(0x16583C), OnPrimary: Rgb(0xF5F2E4),
			Action: Rgb(0x8A6A24), ActionBorder: Rgb(0xE2BC68), Danger: Rgb(0xF09688), Success: Rgb(0x8CD7AA),
			Table: TableMaterial.Velvet, TableTop: Rgb(0x20684A), TableBottom: Rgb(0x0D3426), TableGrain: Rgb(0x7FBF95), TableInk: Rgb(0xFFF6D8), TableDetail: Rgb(0xF0CE82));

		public static AppPalette Of(AppTheme theme) => theme switch
		{
			AppTheme.Daylight => Daylight,
			AppTheme.Emerald => Emerald,
			_ => Midnight
		};

		private static Color Rgb(int rgb) => Color.FromArgb(255, (rgb >> 16) & 255, (rgb >> 8) & 255, rgb & 255);
	}
}
