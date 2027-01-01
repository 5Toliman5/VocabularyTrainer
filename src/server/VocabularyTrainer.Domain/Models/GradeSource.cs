namespace VocabularyTrainer.Domain.Models
{
	// Stored in TrainingReviews and sent over the wire: keep the numbers.
	public enum GradeSource
	{
		// A movement or "I remember", which does not name a grade.
		Quick = 0,
		// A grade picked by its button or key.
		Chosen = 1,
	}
}
