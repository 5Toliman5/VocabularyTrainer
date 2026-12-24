using System.Globalization;
using System.Resources;
using System.Runtime.CompilerServices;

namespace VocabularyTrainer.ApiClient.Resources
{
	// Texts in the language of CultureInfo.CurrentUICulture; English is the fallback.
	internal static class Messages
	{
		private static readonly ResourceManager Manager = new("VocabularyTrainer.ApiClient.Resources.Messages", typeof(Messages).Assembly);

		public static string TooManyRequests => Get();
		public static string Unauthorized => Get();
		public static string InvalidData => Get();

		private static string Get([CallerMemberName] string key = "") =>
			Manager.GetString(key, CultureInfo.CurrentUICulture)
				?? throw new InvalidOperationException($"Missing message resource '{key}'.");
	}
}
