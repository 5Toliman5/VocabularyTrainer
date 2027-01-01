using System.Globalization;

namespace VocabularyTrainer.WinForms.Preferences
{
	internal enum AppLanguage
	{
		English,
		Russian,
		German
	}

	internal static class LanguagePreference
	{
		private const string Name = "language";

		public static AppLanguage Current { get; private set; }

		// Until the user picks one, the Windows display language decides.
		public static void Apply()
		{
			var system = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName switch
			{
				"ru" => AppLanguage.Russian,
				"de" => AppLanguage.German,
				_ => AppLanguage.English
			};

			Current = ThemePreference.Load(Name, system);
			var culture = CultureInfo.GetCultureInfo(CultureName(Current));

			CultureInfo.CurrentCulture = culture;
			CultureInfo.CurrentUICulture = culture;
			CultureInfo.DefaultThreadCurrentCulture = culture;
			CultureInfo.DefaultThreadCurrentUICulture = culture;
		}

		public static bool Save(AppLanguage language) => ThemePreference.Save(Name, language);

		private static string CultureName(AppLanguage language) => language switch
		{
			AppLanguage.Russian => "ru-RU",
			AppLanguage.German => "de-DE",
			_ => "en-US"
		};
	}
}
