using Avalonia;
using Avalonia.Media;
using Avalonia.Styling;
using VocabularyTrainer.Presentation.Resources;
using VocabularyTrainer.Presentation.Settings;
using VocabularyTrainer.Ui.Training;

namespace VocabularyTrainer.Ui.Styling;

/// <summary>Everything a table theme is: its materials, colours and traits. Screens read them while being built.</summary>
/// <remarks>A new theme is one more descriptor here and in <see cref="All"/>; nothing else asks which theme it is.</remarks>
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
	/// <summary>Its name and a line about it, in the language of the moment.</summary>
	public required Func<(string Name, string Hint)> Describe { get; init; }

	/// <summary>The ending of the pictures rendered for this light; see casino.py.</summary>
	public string Tone { get; init; } = "";

	/// <summary>Standard controls in their light variant, and dark writing on the glass.</summary>
	public bool IsLight { get; init; }

	/// <summary>A table for the least light: whatever lies on it is grey and dim.</summary>
	public bool IsDim { get; init; }

	/// <summary>How bright the coloured bands of the decks are.</summary>
	public double BandLight { get; init; } = 1;

	public TableScene Scene { get; init; } = TableScene.Cards;

	private static readonly Look Casino = new(TableTheme.Casino, "table", "chip",
		Hex("#fbf1d5"), Hex("#cbbd9c"), Hex("#e8c875"), Hex("#2b1508"),
		Hex("#f22a1013"), Hex("#4a1c22"), Hex("#1b0a0c"), Hex("#8a6a35"), Hex("#ff9d8a"),
		Hex("#fbf1d5"), Hex("#c4d6bd"), Hex("#d906281a"))
	{ Describe = () => (Strings.TableCasino, Strings.TableCasinoHint) };

	private static readonly Look Evening = new(TableTheme.Evening, "table-evening", "evening",
		Hex("#e4d8bf"), Hex("#a8997d"), Hex("#cfa25c"), Hex("#1c130a"),
		Hex("#f2161c2a"), Hex("#242d40"), Hex("#0d111b"), Hex("#6e5a38"), Hex("#e8907c"),
		Hex("#e4d8bf"), Hex("#b3a488"), Hex("#e0101420"))
	{ Describe = () => (Strings.TableEvening, Strings.TableEveningHint), Tone = "-evening", BandLight = 0.72 };

	private static readonly Look Night = new(TableTheme.Night, "table-night", "night",
		Hex("#bdbdbd"), Hex("#858585"), Hex("#9a9a9a"), Hex("#101010"),
		Hex("#f2121212"), Hex("#232323"), Hex("#090909"), Hex("#424242"), Hex("#b8807a"),
		Hex("#b4b4b4"), Hex("#808080"), Hex("#e60d0d0d"))
	{ Describe = () => (Strings.TableNight, Strings.TableNightHint), Tone = "-night", IsDim = true };

	private static readonly Look Day = new(TableTheme.Day, "table-day", "tag",
		Hex("#35261a"), Hex("#6f604c"), Hex("#2f6a55"), Hex("#fffaf0"),
		Hex("#f5fbf5e8"), Hex("#efe3c8"), Hex("#ffffff"), Hex("#c2a87a"), Hex("#a8321f"),
		Hex("#2e1f12"), Hex("#54422e"), Hex("#eefbf3e0"))
	{ Describe = () => (Strings.TableDay, Strings.TableDayHint), IsLight = true };

	private static readonly Look Chess = new(TableTheme.Chess, "table-chess", "board",
		Hex("#f2e6cc"), Hex("#bda98a"), Hex("#d9b36a"), Hex("#221408"),
		Hex("#f21e140e"), Hex("#3a2718"), Hex("#120a06"), Hex("#8a6b3c"), Hex("#ff9d85"),
		Hex("#f6ecd6"), Hex("#c9b596"), Hex("#e6180f08"))
	{ Describe = () => (Strings.TableChess, Strings.TableChessHint) };

	private static readonly Look Typewriter = new(TableTheme.Typewriter, "table-typewriter", "typekey",
		Hex("#f0e6d0"), Hex("#b5a68a"), Hex("#c9a86a"), Hex("#1d140a"),
		Hex("#f2201610"), Hex("#3a2a1c"), Hex("#150e09"), Hex("#7a6540"), Hex("#ff9d85"),
		Hex("#f0e6d0"), Hex("#bcae92"), Hex("#e61a120c"))
	{ Describe = () => (Strings.TableTypewriter, Strings.TableTypewriterHint), Scene = TableScene.Typing };

	public static FontFamily Serif { get; } = new("Georgia");

	public static Look Current { get; private set; } = Casino;

	/// <summary>In the order they are offered: the evening sits next to the night, wherever their saved numbers are.</summary>
	public static IReadOnlyList<Look> All { get; } = [Day, Evening, Night, Chess, Typewriter, Casino];

	public static Look Of(TableTheme theme) => All.FirstOrDefault(look => look.Theme == theme) ?? Casino;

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
