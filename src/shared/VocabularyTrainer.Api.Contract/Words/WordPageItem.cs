namespace VocabularyTrainer.Api.Contract.Words
{
	public record WordPageItem
	(
		int Id,
		int DeckId,
		string DeckName,
		string Value,
		string PrimaryTranslation,
		string LanguageCode,
		DateTime DateAdded,
		DateTime DateModified
	);
}
