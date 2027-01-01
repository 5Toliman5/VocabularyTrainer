using Common.Wrappers;
using VocabularyTrainer.Application.Abstractions;
using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.Client.Core.Services;
using Server = VocabularyTrainer.Domain.Models;

namespace VocabularyTrainer.Client.Local.Clients
{
	internal sealed class LocalRemindersClient(LocalSession session) : IRemindersClient
	{
		public Task<ReminderSettings> GetSettingsAsync() =>
			session.RunAsync<IApiReminderService, ReminderSettings>(async (service, userId) =>
			{
				var settings = await service.GetSettingsAsync(userId);

				return new ReminderSettings(settings.Enabled, settings.Time, settings.Days);
			});

		public Task<Result> SaveSettingsAsync(ReminderSettings settings) =>
			session.RunAsync<IApiReminderService, Result>(async (service, userId) =>
				(await service.SaveSettingsAsync(userId, new Server.ReminderSettings(settings.Enabled, settings.Time, settings.Days))).Coded());

		public Task<IReadOnlyList<DueForecast>> GetForecastAsync(IReadOnlyList<DateTime> momentsUtc) =>
			session.RunAsync<IApiReminderService, IReadOnlyList<DueForecast>>(async (service, userId) =>
			{
				var result = await service.ForecastAsync(userId, momentsUtc.Select(at => at.ToUniversalTime()).ToList(), []);

				return result.Successful
					? result.Value.Select(item => new DueForecast(item.At, item.Due)).ToList()
					: throw new LocalDataException(LocalDataError.Failed);
			});
	}
}
