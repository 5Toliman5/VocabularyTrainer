namespace VocabularyTrainer.Api.Contract.Words
{
	/// <param name="ReviewId">Reuse the same UUID when retrying one answer. A missing ID starts a new review.</param>
	/// <param name="AnswerShown">Whether the answer was seen before grading; missing means unknown.</param>
	/// <param name="GradeSource">Whether the grade was picked by name; missing means unknown.</param>
	/// <param name="Target">What was tested; missing means recognition of the written word.</param>
	public record ReviewWordRequest(
		int DictionaryId,
		[property: System.Text.Json.Serialization.JsonRequired] ReviewGrade Grade,
		Guid? ReviewId = null,
		bool? AnswerShown = null,
		GradeSource? GradeSource = null,
		TargetKind? Target = null
	);
}
