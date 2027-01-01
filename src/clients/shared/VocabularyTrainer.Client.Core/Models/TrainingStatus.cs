namespace VocabularyTrainer.Client.Core.Models
{
	public record TrainingStatus(DateTime? NextDueAt, int DueCount = 0, int NewCount = 0, int ReviewedToday = 0);
}
