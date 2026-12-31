using Common;
using Common.Wrappers;
using VocabularyTrainer.Application.Abstractions;
using VocabularyTrainer.Application.Resources;
using VocabularyTrainer.Domain.Entities;
using VocabularyTrainer.Domain.Models;
using VocabularyTrainer.Domain.Repositories;
using VocabularyTrainer.Domain.Services;

namespace VocabularyTrainer.Application.Services
{
	public class ReminderService(
		IReminderSettingsRepository settingsRepository,
		IDictionaryRepository dictionaries,
		ITrainingAlgorithmRegistry registry)
		: IApiReminderService
	{
		public async Task<ReminderSettings> GetSettingsAsync(int userId)
		{
			var stored = await settingsRepository.GetAsync(userId);

			if (stored is null) return ReminderSettings.Default;

			var days = Enum.GetValues<DayOfWeek>().Where(day => (stored.Days & Bit(day)) != 0).ToArray();

			return new ReminderSettings(stored.Enabled, new TimeOnly(stored.Minutes / 60, stored.Minutes % 60), days);
		}

		public async Task<Result> SaveSettingsAsync(int userId, ReminderSettings settings)
		{
			if (settings.Days is null || settings.Days.Any(day => !Enum.IsDefined(day)) || (settings.Enabled && settings.Days.Count == 0))
			{
				return Result.Failure(Messages.InvalidReminderSettings, ResultErrorKind.Validation, ErrorCodes.Reminders.InvalidSettings);
			}

			await settingsRepository.SaveAsync(new UserReminderSettings
			{
				UserId = userId,
				Enabled = settings.Enabled,
				Minutes = settings.Time.Hour * 60 + settings.Time.Minute,
				Days = settings.Days.Aggregate(0, (bits, day) => bits | Bit(day)),
			});

			return Result.Success();
		}

		public async Task<Result<IReadOnlyList<DueForecast>>> ForecastAsync(int userId, IReadOnlyList<DateTime> momentsUtc, IReadOnlyList<TargetKind> targets)
		{
			if (momentsUtc.Count is < 1 or > ValidationLimits.MaxForecastMoments || targets.Any(target => !Enum.IsDefined(target)))
			{
				return Result<IReadOnlyList<DueForecast>>.Failure(
					string.Format(Messages.InvalidDueForecast, ValidationLimits.MaxForecastMoments),
					ResultErrorKind.Validation,
					ErrorCodes.Reminders.InvalidForecast);
			}

			var asked = targets.Count == 0 ? [TargetKind.Recognition] : targets.Distinct().ToArray();
			var until = momentsUtc.Max();
			List<DateTime> dueDates = [];

			// Algorithms share a scoped DbContext and must run sequentially.
			foreach (var dictionary in await dictionaries.GetAllAsync(userId))
			{
				if (!registry.IsKnown(dictionary.AlgorithmCode)) continue;
				if (registry.GetByCode(dictionary.AlgorithmCode) is not IScheduledTrainingAlgorithm scheduled) continue;

				foreach (var target in asked)
				{
					dueDates.AddRange(await scheduled.GetDueDatesAsync(userId, dictionary.Id, until, target));
				}
			}

			return Result<IReadOnlyList<DueForecast>>.Success(
				momentsUtc.Select(at => new DueForecast(at, dueDates.Count(due => due <= at))).ToList());
		}

		private static int Bit(DayOfWeek day) => 1 << (int)day;
	}
}
