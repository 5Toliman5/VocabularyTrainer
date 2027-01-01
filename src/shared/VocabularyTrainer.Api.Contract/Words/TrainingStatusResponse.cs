namespace VocabularyTrainer.Api.Contract.Words
{
	public record TrainingStatusResponse(DateTime? NextDueAt, int DueCount = 0, int NewCount = 0, int ReviewedToday = 0);
}
