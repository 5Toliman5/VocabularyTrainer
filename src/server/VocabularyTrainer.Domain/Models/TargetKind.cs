namespace VocabularyTrainer.Domain.Models
{
	// What a review tested; stored in TrainingReviews. Null there also means Recognition: no other cards existed.
	public enum TargetKind
	{
		// The word is shown, its translation is recalled.
		Recognition = 0,

		// The word is heard before it is seen, its meaning is recalled.
		Listening = 1,
	}
}
