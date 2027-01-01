namespace VocabularyTrainer.Domain.Models
{
	public record ReminderSettings(bool Enabled, TimeOnly Time, IReadOnlyList<DayOfWeek> Days)
	{
		// What a user who never chose anything has.
		public static ReminderSettings Default { get; } = new(false, new TimeOnly(19, 0), Enum.GetValues<DayOfWeek>());
	}
}
