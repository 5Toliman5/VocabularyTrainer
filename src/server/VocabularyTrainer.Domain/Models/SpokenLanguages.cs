namespace VocabularyTrainer.Domain.Models
{
	// Languages with a server voice, and so with listening cards. Lower case.
	public static class SpokenLanguages
	{
		public static readonly IReadOnlyList<string> Codes = ["en", "en-us", "en-gb", "de", "de-de", "es", "es-es", "ru", "ru-ru"];
	}
}
