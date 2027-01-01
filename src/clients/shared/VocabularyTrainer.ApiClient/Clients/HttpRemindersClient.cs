using Common.Wrappers;
using System.Globalization;
using System.Net.Http.Json;
using VocabularyTrainer.Api.Contract.Reminders;
using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.Client.Core.Services;

namespace VocabularyTrainer.ApiClient.Clients
{
	internal class HttpRemindersClient(HttpClient httpClient) : IRemindersClient
	{
		public async Task<ReminderSettings> GetSettingsAsync()
		{
			var settings = await httpClient.GetFromJsonAsync<ReminderSettingsContract>("api/v1/me/reminders")
				?? throw new HttpRequestException("The server sent no reminder settings.");

			return new ReminderSettings(settings.Enabled, settings.Time, settings.Days);
		}

		public async Task<Result> SaveSettingsAsync(ReminderSettings settings)
		{
			using var response = await httpClient.PutAsJsonAsync(
				"api/v1/me/reminders", new ReminderSettingsContract(settings.Enabled, settings.Time, settings.Days));

			return await ApiFailures.ToFailureAsync(response) ?? Result.Success();
		}

		public async Task<IReadOnlyList<DueForecast>> GetForecastAsync(IReadOnlyList<DateTime> momentsUtc)
		{
			var query = string.Join('&', momentsUtc.Select(at => $"at={at.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture)}"));
			var response = await httpClient.GetFromJsonAsync<List<DueForecastResponse>>($"api/v1/training/due-forecast?{query}") ?? [];

			return response.Select(item => new DueForecast(item.At, item.Due)).ToList();
		}
	}
}
