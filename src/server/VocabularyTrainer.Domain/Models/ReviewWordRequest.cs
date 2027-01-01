namespace VocabularyTrainer.Domain.Models
{
	public record ReviewWordRequest(int WordId, int UserId, int DeckId, ReviewGrade Grade, Guid? ReviewId = null, bool? AnswerShown = null, GradeSource? GradeSource = null, TargetKind Target = TargetKind.Recognition);
}
