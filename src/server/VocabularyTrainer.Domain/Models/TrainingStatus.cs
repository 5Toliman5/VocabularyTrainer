namespace VocabularyTrainer.Domain.Models
{
	public record TrainingStatus(DateTime? NextDueAt, int DueCount, int NewCount, int ReviewedToday);
}
