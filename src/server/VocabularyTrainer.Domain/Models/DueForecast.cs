namespace VocabularyTrainer.Domain.Models
{
	// How many learned cards will be waiting at a moment if nothing is reviewed before it.
	public record DueForecast(DateTime At, int Due);
}
