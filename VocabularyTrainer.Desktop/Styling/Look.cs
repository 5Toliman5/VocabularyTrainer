using Avalonia;
using Avalonia.Media;
using Avalonia.Styling;
using VocabularyTrainer.Desktop.Settings;

namespace VocabularyTrainer.Desktop.Styling;

/// <summary>The materials and colours of a table theme. Screens read them while being built.</summary>
public sealed record Look(
	TableTheme Theme,
	string Table,
	string Buttons,
	Color Ink,
	Color Muted,
	Color Accent,
	Color OnAccent,
	Color Panel,
	Color Raised,
	Color Field,
	Color Edge,
	Color Danger,
	Color TableInk,
	Color TableMuted,
	Color Plate)
{
	private static readonly Look Casino = new(TableTheme.Casino, "table", "chip",
		Hex("#fbf1d5"), Hex("#cbbd9c"), Hex("#e8c875"), Hex("#2b1508"),
		Hex("#f22a1013"), Hex("#4a1c22"), Hex("#1b0a0c"), Hex("#8a6a35"), Hex("#ff9d8a"),
		Hex("#fbf1d5"), Hex("#c4d6bd"), Hex("#d906281a"));

	private static readonly Look Evening = new(TableTheme.Evening, "table-evening", "evening",
		Hex("#e4d8bf"), Hex("#a8997d"), Hex("#cfa25c"), Hex("#1c130a"),
		Hex("#f2161c2a"), Hex("#242d40"), Hex("#0d111b"), Hex("#6e5a38"), Hex("#e8907c"),
		Hex("#e4d8bf"), Hex("#b3a488"), Hex("#e0101420"));

	private static readonly Look Night = new(TableTheme.Night, "table-night", "night",
		Hex("#bdbdbd"), Hex("#858585"), Hex("#9a9a9a"), Hex("#101010"),
		Hex("#f2121212"), Hex("#232323"), Hex("#090909"), Hex("#424242"), Hex("#b8807a"),
		Hex("#b4b4b4"), Hex("#808080"), Hex("#e60d0d0d"));

	private static readonly Look Day = new(TableTheme.Day, "table-day", "tag",
		Hex("#35261a"), Hex("#6f604c"), Hex("#2f6a55"), Hex("#fffaf0"),
		Hex("#f5fbf5e8"), Hex("#efe3c8"), Hex("#ffffff"), Hex("#c2a87a"), Hex("#a8321f"),
		Hex("#2e1f12"), Hex("#54422e"), Hex("#eefbf3e0"));

	private static readonly Look Chess = new(TableTheme.Chess, "table-chess", "board",
		Hex("#f2e6cc"), Hex("#bda98a"), Hex("#d9b36a"), Hex("#221408"),
		Hex("#f21e140e"), Hex("#3a2718"), Hex("#120a06"), Hex("#8a6b3c"), Hex("#ff9d85"),
		Hex("#f6ecd6"), Hex("#c9b596"), Hex("#e6180f08"));

	private static readonly Look Typewriter = new(TableTheme.Typewriter, "table-typewriter", "typekey",
		Hex("#f0e6d0"), Hex("#b5a68a"), Hex("#c9a86a"), Hex("#1d140a"),
		Hex("#f2201610"), Hex("#3a2a1c"), Hex("#150e09"), Hex("#7a6540"), Hex("#ff9d85"),
		Hex("#f0e6d0"), Hex("#bcae92"), Hex("#e61a120c"));

	public static FontFamily Serif { get; } = new("Georgia");

	public static Look Current { get; private set; } = Casino;

	public static Look Of(TableTheme theme) => theme switch
	{
		TableTheme.Evening => Evening,
		TableTheme.Night => Night,
		TableTheme.Day => Day,
		TableTheme.Chess => Chess,
		TableTheme.Typewriter => Typewriter,
		_ => Casino,
	};

	public bool IsLight => Theme == TableTheme.Day;

	public static IBrush Brush(Color color) => new SolidColorBrush(color);

	/// <summary>Makes the theme current and dresses the standard controls in it.</summary>
	public static void Apply(Application application, TableTheme theme)
	{
		var look = Current = Of(theme);
		application.RequestedThemeVariant = look.IsLight ? ThemeVariant.Light : ThemeVariant.Dark;
		var resources = application.Resources;

		void Set(Color color, params string[] keys)
		{
			foreach (var key in keys)
				resources[key] = new SolidColorBrush(color);
		}

		Set(look.Field, "TextControlBackground", "TextControlBackgroundPointerOver", "TextControlBackgroundFocused",
			"ComboBoxBackground", "ComboBoxBackgroundPointerOver", "ComboBoxBackgroundPressed",
			"CalendarDatePickerBackground", "CalendarDatePickerBackgroundPointerOver", "CalendarDatePickerBackgroundFocused");
		Set(look.Ink, "TextControlForeground", "TextControlForegroundPointerOver", "TextControlForegroundFocused",
			"ComboBoxForeground", "ComboBoxForegroundFocused", "CalendarDatePickerForeground");
		Set(look.Muted, "TextControlPlaceholderForeground", "TextControlPlaceholderForegroundPointerOver", "TextControlPlaceholderForegroundFocused");
		Set(look.Edge, "TextControlBorderBrush", "ComboBoxBorderBrush", "CalendarDatePickerBorderBrush");
		Set(look.Accent, "TextControlBorderBrushPointerOver", "TextControlBorderBrushFocused", "ComboBoxBorderBrushPointerOver",
			"CalendarDatePickerBorderBrushPointerOver");
		Set(look.Raised, "ComboBoxDropDownBackground");
		resources["SystemAccentColor"] = look.Accent;
		resources["SystemAccentColorLight1"] = look.Accent;
		resources["SystemAccentColorDark1"] = look.Accent;
		resources["ControlCornerRadius"] = new CornerRadius(9);
	}

	private static Color Hex(string value) => Color.Parse(value);
}
