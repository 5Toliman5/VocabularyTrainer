using System.Xml.Linq;
using Avalonia.Controls;
using Avalonia.VisualTree;
using Microsoft.Extensions.DependencyInjection;
using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.Client.Core.Services;
using VocabularyTrainer.Presentation;
using VocabularyTrainer.Presentation.Resources;
using VocabularyTrainer.Presentation.Settings;
using VocabularyTrainer.SampleData;
using VocabularyTrainer.Ui.Training;
using VocabularyTrainer.Ui.Views;

namespace VocabularyTrainer.Desktop.Tests;

public sealed class ReminderTests
{
	// A Monday evening.
	private static readonly DateTime Evening = new(2026, 3, 2, 19, 0, 0, DateTimeKind.Local);
	private static readonly ReminderSettings Daily = new(true, new TimeOnly(19, 0), Enum.GetValues<DayOfWeek>());

	private sealed class FakePlatform : IReminderPlatform
	{
		public TimeOnly? Scheduled { get; private set; }
		public List<string> Shown { get; } = [];
		public DateOnly? LastShown { get; set; }

		public void Schedule(TimeOnly at) => Scheduled = at;
		public void Cancel() => Scheduled = null;
		public void Show(string title, string text) => Shown.Add(text);
	}

	private static (Reminders Reminders, FakeBackend Backend, FakePlatform Platform, UiSettings Settings) Arrange(int due = 3)
	{
		var backend = new FakeBackend { Latency = TimeSpan.Zero, Reminders = Daily, DueForecast = due };
		var platform = new FakePlatform();
		var settings = new UiSettings(null);
		return (new Reminders(new FakeRemindersClient(backend), settings, platform), backend, platform, settings);
	}

	[Fact]
	public async Task DueCards_AreAnnouncedOnceADay()
	{
		var (reminders, _, platform, _) = Arrange();

		await reminders.CheckAsync(Evening);
		await reminders.CheckAsync(Evening.AddHours(1));

		Assert.Contains("3", Assert.Single(platform.Shown));
		Assert.Equal(new TimeOnly(19, 0), platform.Scheduled);
	}

	[Theory]
	[InlineData(0, 0, true, true)]
	[InlineData(3, -1, true, true)]
	[InlineData(3, 0, false, true)]
	[InlineData(3, 0, true, false)]
	public async Task NothingIsShown_WithoutCardsBeforeTheTimeOrWhenSwitchedOff(int due, int minutes, bool enabled, bool here)
	{
		var (reminders, backend, platform, settings) = Arrange(due);
		backend.Reminders = Daily with { Enabled = enabled };
		settings.RemindHere = here;

		await reminders.CheckAsync(Evening.AddMinutes(minutes));

		Assert.Empty(platform.Shown);
		Assert.Equal(enabled && here, platform.Scheduled is not null);
	}

	[Fact]
	public void AMissedWakeUp_CountsOnlyOnAChosenDay()
	{
		var monday = Daily with { Days = [DayOfWeek.Monday] };

		Assert.True(Reminders.IsTime(monday, Evening.AddHours(4)));
		Assert.False(Reminders.IsTime(monday, Evening.AddDays(1)));
	}

	[Theory]
	[InlineData(AppPage.Account, "reminders-account")]
	public Task Settings_AreShownAndSaved(AppPage page, string snapshot) => Headless.Run(async () =>
	{
		var platform = new FakePlatform();
		var backend = new FakeBackend { Latency = TimeSpan.Zero };
		var root = new AppRoot(Headless.Services(backend, services => services.AddSingleton<IReminderPlatform>(platform)), new Animator { Instant = true });
		var window = Headless.Show(root, 1360, 1200);
		await root.StartAsync();
		root.Session.GetRequiredService<ShellViewModel>().GoTo(page);
		await Headless.SettleAsync();
		var model = root.Session.GetRequiredService<RemindersViewModel>();
		Assert.True(model.Loaded);
		var card = window.GetVisualDescendants().Single(visual => visual.GetType().Name == "RemindersCard");
		Assert.Equal(9, card.GetVisualDescendants().OfType<CheckBox>().Count());

		model.Enabled = true;
		model.Time = "8:30";
		await model.SaveAsync();
		await Headless.SettleAsync();
		await Headless.SnapshotAsync(window, snapshot);

		Assert.Equal((true, new TimeOnly(8, 30)), (backend.Reminders.Enabled, backend.Reminders.Time));
		Assert.Equal(new TimeOnly(8, 30), platform.Scheduled);
		window.Close();
	});

	[Fact]
	public async Task TheWakeUp_ReadsTheLocalDatabase()
	{
		var folder = Directory.CreateTempSubdirectory("vt-remind-").FullName;
		var platform = new FakePlatform();
		try
		{
			using var services = AppServices.BuildLocal(folder, new UiSettings(null), collection => collection.AddSingleton<IReminderPlatform>(platform));
			using (var scope = services.CreateScope())
			{
				Assert.True(await scope.ServiceProvider.GetRequiredService<IAccountClient>().TryRestoreSessionAsync());
				var client = scope.ServiceProvider.GetRequiredService<IRemindersClient>();
				Assert.True((await client.SaveSettingsAsync(Daily)).Successful);
			}

			await ReminderRun.CheckAsync(services, DateTime.Today.AddHours(20));

			Assert.Equal(new TimeOnly(19, 0), platform.Scheduled);
			Assert.Empty(platform.Shown);
		}
		finally
		{
			Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
			Directory.Delete(folder, true);
		}
	}

	[Fact]
	public void TheTask_RunsDailyCatchesUpAndKeepsPathsWhole()
	{
		var arguments = WindowsReminders.CommandLine(["--remind", "--data", @"C:\My words\"]);
		var task = XDocument.Parse(WindowsReminders.TaskXml(new TimeOnly(7, 5), @"PC\A & B", @"C:\Program <1>\app.exe", arguments).Replace("UTF-16", "UTF-8"));
		string Value(string name) => task.Descendants().Single(element => element.Name.LocalName == name).Value;

		Assert.Equal(@"--remind --data ""C:\My words""", Value("Arguments"));
		Assert.Equal(@"C:\Program <1>\app.exe", Value("Command"));
		Assert.EndsWith("T07:05:00", Value("StartBoundary"));
		Assert.Equal("true", Value("StartWhenAvailable"));
	}

	/// <summary>Puts one notification on the screen. VT_LIVE_TOAST is the program a click on it starts.</summary>
	[Fact]
	public void Windows_ShowsTheNotification()
	{
		var program = Environment.GetEnvironmentVariable("VT_LIVE_TOAST");
		Assert.SkipWhen(program is null, "Shows a notification on this computer.");
		Assert.SkipUnless(OperatingSystem.IsWindowsVersionAtLeast(10, 0, 19041), "Windows only.");
#pragma warning disable CA1416
		Assert.True(File.Exists(program));
		new WindowsReminders(program!, [], Path.GetTempPath()).Show("Пора повторить", "Карточек ждёт повторения: 3 (проверка)");
#pragma warning restore CA1416
	}

	/// <summary>Registers a task of its own name with the real Task Scheduler and removes it.</summary>
	[Fact]
	public void TheTaskScheduler_AcceptsTheTask()
	{
		Assert.SkipUnless(Environment.GetEnvironmentVariable("VT_LIVE_TASK") == "1", "Changes the Task Scheduler of this computer.");
		Assert.SkipUnless(OperatingSystem.IsWindowsVersionAtLeast(10, 0, 19041), "Windows only.");
#pragma warning disable CA1416
		var reminders = new WindowsReminders(Environment.ProcessPath!, [], Path.GetTempPath(), $"VocabularyTrainer test {Guid.NewGuid():N}");

		try
		{
			reminders.Schedule(new TimeOnly(19, 0));
			reminders.Schedule(new TimeOnly(20, 30));
		}
		finally
		{
			reminders.Cancel();
		}
#pragma warning restore CA1416
	}
}
