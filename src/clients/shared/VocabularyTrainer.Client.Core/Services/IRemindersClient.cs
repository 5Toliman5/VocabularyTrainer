using Common.Wrappers;
using VocabularyTrainer.Client.Core.Models;

namespace VocabularyTrainer.Client.Core.Services
{
	public interface IRemindersClient
	{
		Task<ReminderSettings> GetSettingsAsync();
		Task<Result> SaveSettingsAsync(ReminderSettings settings);
		Task<IReadOnlyList<DueForecast>> GetForecastAsync(IReadOnlyList<DateTime> momentsUtc);
	}
}
