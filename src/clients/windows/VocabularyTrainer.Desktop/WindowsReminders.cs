using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Security;
using System.Text;
using Microsoft.Win32;
using Windows.Data.Xml.Dom;
using Windows.UI.Notifications;
using VocabularyTrainer.Presentation;

namespace VocabularyTrainer.Desktop;

/// <summary>A daily task of the Windows user and a notification that opens the application when clicked.</summary>
/// <param name="arguments">What the application was started with that says where the words are.</param>
[SupportedOSPlatform("windows10.0.19041.0")]
internal sealed class WindowsReminders(string program, IReadOnlyList<string> arguments, string stateFolder, string? taskName = null) : IReminderPlatform
{
	private const string AppId = "VocabularyTrainer.Desktop";
	private const string Protocol = "vocabularytrainer";

	// Task names are shared by all users of the computer.
	private static string DefaultTaskName => $"VocabularyTrainer reminder ({Environment.UserName})";
	private string TaskName => taskName ?? DefaultTaskName;

	private string StateFile => Path.Combine(stateFolder, "last-reminder.txt");

	public DateOnly? LastShown
	{
		get => File.Exists(StateFile) && DateOnly.TryParseExact(File.ReadAllText(StateFile), "O", out var day) ? day : null;
		set
		{
			Directory.CreateDirectory(stateFolder);
			File.WriteAllText(StateFile, value?.ToString("O", CultureInfo.InvariantCulture) ?? "");
		}
	}

	public void Schedule(TimeOnly at)
	{
		var file = Path.Combine(Path.GetTempPath(), $"vocabulary-reminder-{Guid.NewGuid():N}.xml");
		try
		{
			var user = $"{Environment.UserDomainName}\\{Environment.UserName}";
			File.WriteAllText(file, TaskXml(at, user, program, CommandLine(["--remind", .. arguments])), Encoding.Unicode);
			var (code, error) = Run("/Create", "/TN", TaskName, "/XML", file, "/F");
			if (code != 0)
				throw new InvalidOperationException($"The reminder task was not created: {error}");
		}
		finally
		{
			File.Delete(file);
		}
	}

	public void Cancel() => Delete(TaskName);

	// There may be no task, which schtasks reports as a failure.
	private static void Delete(string name) => Run("/Delete", "/TN", name, "/F");

	/// <summary>For uninstalling: a task or a link must not outlive the program.</summary>
	public static void Unregister()
	{
		Delete(DefaultTaskName);
		Registry.CurrentUser.DeleteSubKeyTree($@"Software\Classes\{Protocol}", false);
		Registry.CurrentUser.DeleteSubKeyTree($@"Software\Classes\AppUserModelId\{AppId}", false);
	}

	public void Show(string title, string text)
	{
		Register();
		var xml = new XmlDocument();
		xml.LoadXml($"""
			<toast activationType="protocol" launch="{Protocol}:train">
				<visual><binding template="ToastGeneric">
					<text>{SecurityElement.Escape(title)}</text>
					<text>{SecurityElement.Escape(text)}</text>
				</binding></visual>
			</toast>
			""");
		ToastNotificationManager.CreateToastNotifier(AppId).Show(new ToastNotification(xml));
	}

	// An unpackaged program names itself in the registry, and there says what a click on its notification starts.
	private void Register()
	{
		using (var app = Registry.CurrentUser.CreateSubKey($@"Software\Classes\AppUserModelId\{AppId}"))
			app.SetValue("DisplayName", "Vocabulary Trainer");

		using var protocol = Registry.CurrentUser.CreateSubKey($@"Software\Classes\{Protocol}");
		protocol.SetValue("", "URL:Vocabulary Trainer");
		protocol.SetValue("URL Protocol", "");
		using var command = protocol.CreateSubKey(@"shell\open\command");
		// The address that was clicked is not passed on: any web page may write one.
		command.SetValue("", $"\"{program}\" {CommandLine(["--open", .. arguments])}");
	}

	internal static string TaskXml(TimeOnly at, string user, string program, string arguments) => $"""
		<?xml version="1.0" encoding="UTF-16"?>
		<Task version="1.2" xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task">
			<Triggers>
				<CalendarTrigger>
					<StartBoundary>2020-01-01T{at.ToString("HH:mm", CultureInfo.InvariantCulture)}:00</StartBoundary>
					<ScheduleByDay><DaysInterval>1</DaysInterval></ScheduleByDay>
				</CalendarTrigger>
			</Triggers>
			<Principals>
				<Principal>
					<UserId>{SecurityElement.Escape(user)}</UserId>
					<LogonType>InteractiveToken</LogonType>
					<RunLevel>LeastPrivilege</RunLevel>
				</Principal>
			</Principals>
			<Settings>
				<MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>
				<DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
				<StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
				<StartWhenAvailable>true</StartWhenAvailable>
				<ExecutionTimeLimit>PT5M</ExecutionTimeLimit>
			</Settings>
			<Actions>
				<Exec>
					<Command>{SecurityElement.Escape(program)}</Command>
					<Arguments>{SecurityElement.Escape(arguments)}</Arguments>
				</Exec>
			</Actions>
		</Task>
		""";

	// A trailing backslash would otherwise escape the closing quote.
	internal static string CommandLine(IEnumerable<string> arguments) => string.Join(' ', arguments.Select(argument =>
		argument.StartsWith("--", StringComparison.Ordinal) ? argument : $"\"{argument.TrimEnd('\\')}\""));

	private static (int Code, string Error) Run(params string[] arguments)
	{
		var start = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "schtasks.exe"))
		{
			CreateNoWindow = true,
			UseShellExecute = false,
			RedirectStandardOutput = true,
			RedirectStandardError = true,
		};
		foreach (var argument in arguments)
			start.ArgumentList.Add(argument);

		using var process = Process.Start(start)!;
		var output = process.StandardOutput.ReadToEndAsync();
		var error = process.StandardError.ReadToEnd();
		process.WaitForExit();
		_ = output.Result;
		return (process.ExitCode, error.Trim());
	}

	/// <summary>Brings an already open window of this program to the front.</summary>
	public static bool ShowRunning()
	{
		using var current = Process.GetCurrentProcess();
		foreach (var other in Process.GetProcessesByName(current.ProcessName))
		{
			using (other)
			{
				if (other.Id == current.Id || other.MainWindowHandle == 0)
					continue;

				if (IsIconic(other.MainWindowHandle))
					ShowWindow(other.MainWindowHandle, Restore);
				SetForegroundWindow(other.MainWindowHandle);
				return true;
			}
		}

		return false;
	}

	private const int Restore = 9;

	[DllImport("user32.dll")]
	private static extern bool SetForegroundWindow(nint window);

	[DllImport("user32.dll")]
	private static extern bool ShowWindow(nint window, int command);

	[DllImport("user32.dll")]
	private static extern bool IsIconic(nint window);
}
