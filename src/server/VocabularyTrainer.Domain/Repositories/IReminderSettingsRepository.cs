using VocabularyTrainer.Domain.Entities;

namespace VocabularyTrainer.Domain.Repositories
{
	public interface IReminderSettingsRepository
	{
		Task<UserReminderSettings?> GetAsync(int userId);
		Task SaveAsync(UserReminderSettings settings);
	}
}
