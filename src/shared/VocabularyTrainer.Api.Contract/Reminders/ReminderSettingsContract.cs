namespace VocabularyTrainer.Api.Contract.Reminders;

/// <summary>Shared by every device of the account. The time is read on each device's own clock.</summary>
public record ReminderSettingsContract(bool Enabled, TimeOnly Time, IReadOnlyList<DayOfWeek> Days);
