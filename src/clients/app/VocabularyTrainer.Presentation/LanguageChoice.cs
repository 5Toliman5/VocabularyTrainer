using System.Globalization;
using Common;
using VocabularyTrainer.Presentation.Resources;

namespace VocabularyTrainer.Presentation;

public sealed record LanguageChoice(string Code, string Name)
{
	public override string ToString() => Name;

	public static IReadOnlyList<LanguageChoice> All() =>
	[
		.. CultureInfo.GetCultures(CultureTypes.NeutralCultures)
			.Where(culture => culture.Name.Length is > 0 and <= ValidationLimits.LanguageCodeLength)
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
