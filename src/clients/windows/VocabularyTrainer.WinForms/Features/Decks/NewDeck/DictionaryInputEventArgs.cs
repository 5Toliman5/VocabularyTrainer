namespace VocabularyTrainer.WinForms.Features.Decks.NewDeck
{
	public class DictionaryInputEventArgs(string name, string? languageCode, string algorithmCode, Color color) : EventArgs
	{
		public string Name { get; } = name;
		public string LanguageCode { get; } = languageCode;
		public string AlgorithmCode { get; } = algorithmCode;
		public Color Color { get; } = color;
	}
}
