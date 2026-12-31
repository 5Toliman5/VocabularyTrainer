using Common.Wrappers;
using VocabularyTrainer.Domain.Models;

namespace VocabularyTrainer.Application.Abstractions
{
	public interface IApiReminderService
	{
		Task<ReminderSettings> GetSettingsAsync(int userId);
		Task<Result> SaveSettingsAsync(int userId, ReminderSettings settings);

		// Counts only decks whose algorithm schedules cards.
		Task<Result<IReadOnlyList<DueForecast>>> ForecastAsync(int userId, IReadOnlyList<DateTime> momentsUtc, IReadOnlyList<TargetKind> targets);
	}
}
