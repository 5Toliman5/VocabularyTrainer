namespace VocabularyTrainer.Client.Core.Models
{
	public record ReviewWordRequest(int WordId, int DeckId, ReviewGrade Grade, Guid ReviewId, bool? AnswerShown = null, GradeSource? GradeSource = null);
}
