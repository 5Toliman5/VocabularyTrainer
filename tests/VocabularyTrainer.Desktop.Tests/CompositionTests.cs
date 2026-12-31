using System.Runtime.CompilerServices;
using VocabularyTrainer.Presentation.Settings;

namespace VocabularyTrainer.Desktop.Tests;

public sealed class CompositionTests
{
	// The server arrives by replacing one registration, so no screen may know the fakes.
	[Theory]
	[InlineData("VocabularyTrainer.Presentation")]
	[InlineData("VocabularyTrainer.Ui")]
	public void Screens_DoNotReferenceTheFakes(string folder)
	{
		var sources = Directory.GetFiles(Path.Combine(Root(), "src/clients/app", folder), "*.cs", SearchOption.AllDirectories)
			.Where(source => !source.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")).ToArray();

		Assert.NotEmpty(sources);
		Assert.All(sources, source => Assert.DoesNotContain("Fake", File.ReadAllText(source)));
	}

	[Fact]
	public void DeckFaces_SurviveRestartAndApplyAllSeparatelyForEachMode()
	{
		var path = Path.Combine(Path.GetTempPath(), $"vt-faces-{Guid.NewGuid():N}.json");
		try
		{
			var settings = new UiSettings(path) { Face = CardFace.Silver };
			Assert.Equal(CardFace.Silver, settings.DeckFace(1));
			settings.SetDeckFace(1, CardFace.Royal);
			settings.SetDeckFace(2, CardFace.Blueprint);
			settings.LocalMode = true;
			settings.SetDeckFace(1, CardFace.Parchment);
			var restored = new UiSettings(path);
			Assert.Equal(CardFace.Parchment, restored.DeckFace(1));
			restored.LocalMode = false;
			Assert.Equal(CardFace.Royal, restored.DeckFace(1));
			Assert.Equal(CardFace.Blueprint, restored.DeckFace(2));
			restored.SetAllDeckFaces(CardFace.Medallions);
			restored = new UiSettings(path);
			Assert.Equal(CardFace.Medallions, restored.DeckFace(1));
			Assert.Equal(CardFace.Medallions, restored.DeckFace(2));
			Assert.Equal(CardFace.Medallions, restored.DeckFace(99));
			restored.LocalMode = true;
			Assert.Equal(CardFace.Parchment, restored.DeckFace(1));
			restored.ForgetDeckFace(1);
			Assert.Equal(CardFace.Silver, restored.DeckFace(1));
		}
		finally
		{
			File.Delete(path);
		}
	}

	[Fact]
	public void Settings_SurviveARestartAndADamagedFile()
	{
		var path = Path.Combine(Path.GetTempPath(), $"vt-settings-{Guid.NewGuid():N}.json");
		try
		{
			_ = new UiSettings(path) { Theme = TableTheme.Day, Face = CardFace.Royal, Sounds = false, DefaultDeckLanguage = "de", NativeLanguage = "ru" };
			var restored = new UiSettings(path);
			Assert.Equal((TableTheme.Day, CardFace.Royal, false), (restored.Theme, restored.Face, restored.Sounds));
			Assert.Equal("de", restored.DefaultDeckLanguage);
			Assert.Equal("ru", restored.NativeLanguage);
			restored.NativeLanguage = null;
			Assert.Null(new UiSettings(path).NativeLanguage);
			restored.DefaultDeckLanguage = null;
			Assert.Null(new UiSettings(path).DefaultDeckLanguage);

			File.WriteAllText(path, "{ not json");
			Assert.Equal(TableTheme.Casino, new UiSettings(path).Theme);
		}
		finally
		{
			File.Delete(path);
		}
	}

	private static string Root([CallerFilePath] string source = "") => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(source)!, "..", ".."));
}
