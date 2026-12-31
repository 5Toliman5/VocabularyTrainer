using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.Client.Core.Services;
using VocabularyTrainer.Presentation.Resources;
using VocabularyTrainer.Presentation.Settings;

namespace VocabularyTrainer.Presentation;

/// <summary>What a platform does for reminders. A head without them registers none.</summary>
public interface IReminderPlatform
{
	/// <summary>Wakes the application every day at this time, replacing an earlier wish.</summary>
	void Schedule(TimeOnly at);

	void Cancel();

	void Show(string title, string text);

	/// <summary>The day of the last notification on this device.</summary>
	DateOnly? LastShown { get; set; }
}

/// <summary>Keeps the device in step with the account and shows today's reminder when it is due.</summary>
public sealed class Reminders(IRemindersClient client, UiSettings settings, IReminderPlatform platform)
{
	public async Task SyncAsync()
	{
		Apply(await client.GetSettingsAsync());
	}

	/// <summary>For the wake-up: the settings and the count are asked at this very moment.</summary>
	public async Task CheckAsync(DateTime now)
	{
		var wanted = await client.GetSettingsAsync();
		Apply(wanted);

		var today = DateOnly.FromDateTime(now);
		if (!settings.RemindHere || !IsTime(wanted, now) || platform.LastShown == today)
			return;

		var due = (await client.GetForecastAsync([now.ToUniversalTime()]))[0].Due;
		if (due == 0)
			return;

		platform.Show(Strings.ReminderTitle, string.Format(Strings.ReminderText, due));
		platform.LastShown = today;
	}

	public void Apply(ReminderSettings wanted)
	{
		if (wanted.Enabled && settings.RemindHere)
			platform.Schedule(wanted.Time);
		else
			platform.Cancel();
	}

	// A wake-up missed while the computer slept still counts, but only on its own day.
	public static bool IsTime(ReminderSettings wanted, DateTime now) =>
		wanted.Enabled && wanted.Days.Contains(now.DayOfWeek) && TimeOnly.FromDateTime(now) >= wanted.Time;
}
