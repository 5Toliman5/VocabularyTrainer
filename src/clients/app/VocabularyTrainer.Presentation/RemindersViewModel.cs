using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.Client.Core.Services;
using VocabularyTrainer.Presentation.Resources;
using VocabularyTrainer.Presentation.Settings;

namespace VocabularyTrainer.Presentation;

/// <summary>The reminder settings of the account, and whether this computer shows them.</summary>
public sealed partial class RemindersViewModel(
	IRemindersClient client, UiSettings settings, ActionRunner runner, IDialogs dialogs, Reminders? reminders = null) : ObservableObject
{
	[ObservableProperty]
	private bool _enabled;

	[ObservableProperty]
	private string _time = "";

	[ObservableProperty]
	private bool _here = true;

	/// <summary>Nothing may be saved over settings that were never read.</summary>
	[ObservableProperty]
	private bool _loaded;

	/// <summary>Indexed by <see cref="DayOfWeek"/>.</summary>
	public bool[] Days { get; } = new bool[7];

	public bool CanRemindHere => reminders is not null;

	public Task LoadAsync() => runner.ReportAsync(async () =>
	{
		var wanted = await client.GetSettingsAsync();
		foreach (var day in Enum.GetValues<DayOfWeek>())
			Days[(int)day] = wanted.Days.Contains(day);
		Enabled = wanted.Enabled;
		Time = wanted.Time.ToString("HH:mm", CultureInfo.InvariantCulture);
		Here = settings.RemindHere;
		Loaded = true;
		OnPropertyChanged(nameof(Days));
	});

	public Task SaveAsync() => runner.RunAsync(async () =>
	{
		if (!TimeOnly.TryParseExact(Time.Trim(), ["H:mm", "HH:mm"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var at))
		{
			dialogs.ShowError(Strings.ReminderTimeInvalid);
			return;
		}

		var wanted = new ReminderSettings(Enabled, at, [.. Enum.GetValues<DayOfWeek>().Where(day => Days[(int)day])]);
		var saved = await client.SaveSettingsAsync(wanted);
		if (!saved.Successful)
		{
			dialogs.ShowError(saved.ErrorMessage);
			return;
		}

		settings.RemindHere = Here;
		reminders?.Apply(wanted);
		dialogs.ShowInfo(Strings.ReminderSaved);
	});
}
