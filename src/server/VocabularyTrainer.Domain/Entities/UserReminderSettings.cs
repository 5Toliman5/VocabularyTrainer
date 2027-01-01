namespace VocabularyTrainer.Domain.Entities
{
	public class UserReminderSettings
	{
		public int UserId { get; set; }
		public bool Enabled { get; set; }
		// Minutes since midnight by the clock of whichever device reminds.
		public int Minutes { get; set; }
		// One bit per DayOfWeek, Sunday the lowest.
		public int Days { get; set; }
	}
}
