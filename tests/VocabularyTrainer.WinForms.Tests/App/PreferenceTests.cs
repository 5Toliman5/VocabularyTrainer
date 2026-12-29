using System.Globalization;
using VocabularyTrainer.WinForms.Preferences;

namespace VocabularyTrainer.WinForms.Tests.AppTests
{
	public sealed class PreferenceTests : IDisposable
	{
		private readonly string _directory = Path.Combine(Path.GetTempPath(), $"vt-{Guid.NewGuid():N}");

		// ThemePreference has a fixed folder in the real profile, so only throwaway names are written there.
		private readonly string _name = $"test-{Guid.NewGuid():N}";

		private string ThemeFile => Path.Combine(
			Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
			"VocabularyTrainer", "preferences", $"{_name}.txt");

		public void Dispose()
		{
			File.Delete(ThemeFile);
			if (Directory.Exists(_directory)) Directory.Delete(_directory, recursive: true);
		}

		[Fact]
		public void Theme_IsSavedAndLoaded()
		{
			Assert.Equal(AppLanguage.German, ThemePreference.Load(_name, AppLanguage.German));

			Assert.True(ThemePreference.Save(_name, AppLanguage.Russian));

			Assert.Equal(AppLanguage.Russian, ThemePreference.Load(_name, AppLanguage.German));
		}

		[Theory]
		[InlineData("garbage")]
		[InlineData("999")]
		public void Theme_FallsBackOnAnUnknownValue(string content)
		{
			ThemePreference.Save(_name, AppLanguage.English);
			File.WriteAllText(ThemeFile, content);

			Assert.Equal(AppLanguage.German, ThemePreference.Load(_name, AppLanguage.German));
		}

		[Fact]
		public void Language_AppliesACultureMatchingTheChoice()
		{
			var culture = CultureInfo.CurrentCulture;
			var uiCulture = CultureInfo.CurrentUICulture;

			try
			{
				LanguagePreference.Apply();

				var expected = LanguagePreference.Current switch
				{
					AppLanguage.Russian => "ru-RU",
					AppLanguage.German => "de-DE",
					_ => "en-US"
				};
				Assert.Equal(expected, CultureInfo.CurrentUICulture.Name);
			}
			finally
			{
				CultureInfo.CurrentCulture = culture;
				CultureInfo.CurrentUICulture = uiCulture;
				CultureInfo.DefaultThreadCurrentCulture = null;
				CultureInfo.DefaultThreadCurrentUICulture = null;
			}
		}

		[Fact]
		public void DeletionConfirmation_IsRememberedPerUser()
		{
			var preference = new WordDeletionPreference(_directory);
			var changes = 0;
			preference.Changed += (_, _) => changes++;
			preference.Load(1);

			Assert.True(preference.SetSkip(true));
			Assert.True(preference.SetSkip(true));
			preference.Load(2);
			Assert.False(preference.SkipConfirmation);
			preference.Load(1);

			Assert.True(preference.SkipConfirmation);
			Assert.Equal(1, changes);
		}

		[Fact]
		public void DeletionConfirmation_CannotBeChangedBeforeUserIsLoaded()
		{
			Assert.False(new WordDeletionPreference(_directory).SetSkip(true));
		}

		[Fact]
		public void DeletionConfirmation_ReportsAStorageFailure()
		{
			// A file where the folder should be makes every write fail.
			File.WriteAllText(_directory, string.Empty);

			try
			{
				var preference = new WordDeletionPreference(_directory);
				preference.Load(1);

				Assert.False(preference.SetSkip(true));
				Assert.False(preference.SkipConfirmation);
			}
			finally
			{
				File.Delete(_directory);
			}
		}
	}
}
