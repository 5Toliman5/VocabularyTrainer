namespace VocabularyTrainer.Client.Core.Models
{
	public record ReminderSettings(bool Enabled, TimeOnly Time, IReadOnlyList<DayOfWeek> Days);

	public record DueForecast(DateTime At, int Due);
}
