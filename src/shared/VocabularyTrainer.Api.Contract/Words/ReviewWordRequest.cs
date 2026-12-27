namespace VocabularyTrainer.Api.Contract.Words
{
	/// <param name="ReviewId">Reuse the same UUID when retrying one answer. A missing ID starts a new review.</param>
	public record ReviewWordRequest(
		int DictionaryId,
		[property: System.Text.Json.Serialization.JsonRequired] ReviewGrade Grade,
		Guid? ReviewId = null
	);
}
