using System.Globalization;
using VocabularyTrainer.Presentation.Resources;

namespace VocabularyTrainer.Presentation;

public sealed record LanguageChoice(string Code, string Name)
{
	private static readonly string[] SupportedCodes =
	[
		"af", "am", "ar", "bn", "bg", "ca", "zh", "hr", "cs", "da", "nl", "en", "en-US", "en-GB",
		"et", "fi", "fr", "de", "el", "he", "hi", "hu", "id", "it", "ja", "ko", "lv", "lt",
		"ms", "no", "fa", "pl", "pt", "ro", "ru", "sr", "sk", "sl", "es", "es-ES", "sw", "sv",
		"ta", "te", "th", "tr", "uk", "ur", "vi",
	];

	public override string ToString() => Name;

	public static IReadOnlyList<LanguageChoice> All() =>
	[
		.. SupportedCodes.Select(CultureInfo.GetCultureInfo)
			.Select(culture => new LanguageChoice(culture.Name, culture.DisplayName))
			.OrderBy(choice => choice.Name, StringComparer.CurrentCultureIgnoreCase),
	];

	public static string NameOf(string? code)
	{
		if (string.IsNullOrEmpty(code))
			return Strings.NoLanguage;

		try
		{
			return CultureInfo.GetCultureInfo(code).DisplayName;
		}
		catch (CultureNotFoundException)
		{
			return code;
		}
	}
}
