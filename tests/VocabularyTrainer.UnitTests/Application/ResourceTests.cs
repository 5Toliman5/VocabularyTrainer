using System.Collections;
using System.Globalization;
using System.Reflection;
using System.Resources;
using System.Text.RegularExpressions;

namespace VocabularyTrainer.UnitTests.ApplicationTests;

public partial class ResourceTests
{
	public static TheoryData<string, string> Bundles
	{
		get
		{
			TheoryData<string, string> data = new();

			foreach (var assembly in new[] { "VocabularyTrainer.Application", "VocabularyTrainer.ApiClient" })
			{
				data.Add(assembly, "ru");
				data.Add(assembly, "de");
				data.Add(assembly, "es");
			}

			return data;
		}
	}

	[Theory]
	[MemberData(nameof(Bundles))]
	public void Translation_HasTheSameKeysAndPlaceholders(string assemblyName, string culture)
	{
		var manager = new ResourceManager($"{assemblyName}.Resources.Messages", Assembly.Load(assemblyName));
		var english = Read(manager, CultureInfo.InvariantCulture);
		var translated = Read(manager, CultureInfo.GetCultureInfo(culture));

		Assert.NotEmpty(english);
		Assert.Equal(english.Keys.Order(), translated.Keys.Order());

		foreach (var (key, value) in english)
		{
			Assert.False(string.IsNullOrWhiteSpace(translated[key]), key);
			Assert.Equal(Placeholders(value), Placeholders(translated[key]));
		}
	}

	[Theory]
	[InlineData("VocabularyTrainer.Application")]
	[InlineData("VocabularyTrainer.ApiClient")]
	public void EveryMessageProperty_HasAResource(string assemblyName)
	{
		var type = Assembly.Load(assemblyName).GetType($"{assemblyName}.Resources.Messages", throwOnError: true)!;
		var properties = type.GetProperties(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)
			.Where(property => property.PropertyType == typeof(string))
			.ToList();

		Assert.NotEmpty(properties);
		Assert.All(properties, property => Assert.False(string.IsNullOrEmpty((string?)property.GetValue(null)), property.Name));
	}

	private static Dictionary<string, string> Read(ResourceManager manager, CultureInfo culture)
	{
		var set = manager.GetResourceSet(culture, createIfNotExists: true, tryParents: false);
		Assert.NotNull(set);

		return set.Cast<DictionaryEntry>().ToDictionary(entry => (string)entry.Key, entry => (string)entry.Value!);
	}

	private static IEnumerable<string> Placeholders(string value) =>
		Placeholder().Matches(value).Select(match => match.Value).Distinct().Order();

	[GeneratedRegex(@"\{\d+[^}]*\}")]
	private static partial Regex Placeholder();
}
