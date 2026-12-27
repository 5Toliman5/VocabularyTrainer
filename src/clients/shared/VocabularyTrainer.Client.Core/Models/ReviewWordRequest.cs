namespace VocabularyTrainer.Client.Core.Models
{
	public record ReviewWordRequest(int WordId, int DictionaryId, ReviewGrade Grade, Guid ReviewId);
}
