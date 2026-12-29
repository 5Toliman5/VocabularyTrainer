using VocabularyTrainer.Client.Local;
using VocabularyTrainer.WinForms.Shared;

namespace VocabularyTrainer.WinForms.AppStart
{
	// "--data <folder>" keeps the database and the logs elsewhere, for development and tests.
	internal static class DataFolder
	{
		public static string From(string[] args)
		{
			var at = Array.IndexOf(args, "--data");

			if (at < 0) return DependencyInjection.DefaultDataFolder;
			if (at + 1 >= args.Length || string.IsNullOrWhiteSpace(args[at + 1]) || args[at + 1].StartsWith("--"))
			{
				throw new ArgumentException(Constants.DataFolderRequired);
			}

			return Path.GetFullPath(args[at + 1]);
		}
	}
}
