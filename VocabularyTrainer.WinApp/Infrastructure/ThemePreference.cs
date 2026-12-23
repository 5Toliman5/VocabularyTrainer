namespace VocabularyTrainer.WinApp.Infrastructure
{
	internal static class ThemePreference
	{
		public const string Card = "card-theme";
		public const string App = "app-theme";

		private static readonly string Folder = Path.Combine(
			Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
			"VocabularyTrainer", "preferences");

		public static T Load<T>(string name, T fallback) where T : struct, Enum
		{
			try
			{
				var path = Path.Combine(Folder, $"{name}.txt");
				return File.Exists(path)
					&& Enum.TryParse<T>(File.ReadAllText(path), out var value)
					&& Enum.IsDefined(value)
						? value
						: fallback;
			}
			catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
			{
				return fallback;
			}
		}

		public static bool Save<T>(string name, T value) where T : struct, Enum
		{
			try
			{
				Directory.CreateDirectory(Folder);
				File.WriteAllText(Path.Combine(Folder, $"{name}.txt"), value.ToString());
				return true;
			}
			catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
			{
				return false;
			}
		}
	}
}
