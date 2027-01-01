using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Threading;
using Microsoft.Extensions.DependencyInjection;
using Velopack;
using VocabularyTrainer.SampleData;
using VocabularyTrainer.Presentation;
using VocabularyTrainer.Presentation.Resources;
using VocabularyTrainer.Desktop.Session;
using VocabularyTrainer.Ui;
using VocabularyTrainer.Presentation.Settings;
using VocabularyTrainer.Ui.Training;
using VocabularyTrainer.Ui.Views;

namespace VocabularyTrainer.Desktop;

internal static class Program
{
	[STAThread]
	public static void Main(string[] args)
	{
		// First: the setup and the updater start the program with arguments of their own and expect it to end.
		var velopack = VelopackApp.Build();
		if (OperatingSystem.IsWindowsVersionAtLeast(10, 0, 19041))
			velopack.OnBeforeUninstallFastCallback(_ => WindowsReminders.Unregister());
		velopack.Run();

		if (args.Contains("--remind"))
		{
			Remind(args);
			return;
		}

		// A click on a notification: an open window is enough.
		if (args.Contains("--open") && OperatingSystem.IsWindowsVersionAtLeast(10, 0, 19041) && WindowsReminders.ShowRunning())
			return;

		BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
	}

	private static void Remind(string[] args)
	{
		var log = new FileErrorLog(FileErrorLog.DefaultFolder);
		try
		{
			var offlineOnly = ClientConfig.IsOfflineOnly(AppContext.BaseDirectory);
			var settings = new UiSettings(DesktopApp.SettingsPath(args, sample: false, offlineOnly));
			var server = offlineOnly ? null : ClientConfig.ApiAddress(args, AppContext.BaseDirectory);
			if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 19041) || (!offlineOnly && server is null && !settings.LocalMode))
				return;

			ShellViewModel.ApplyLanguage(settings);
			void Add(IServiceCollection services)
			{
				services.AddSingleton<IErrorLog>(log);
				services.AddSingleton<IReminderPlatform>(DesktopApp.Platform(args));
			}
			using var services = server is null || settings.LocalMode
				? AppServices.BuildLocal(DesktopApp.DataFolder(args), settings, Add)
				: AppServices.BuildForServer(server, settings, Add);
			ReminderRun.CheckAsync(services, DateTime.Now).GetAwaiter().GetResult();
		}
		catch (Exception ex)
		{
			log.Write(ex);
		}
	}

	public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<DesktopApp>()
		.UsePlatformDetect()
		.With(new SkiaOptions { MaxGpuResourceSizeBytes = App.GpuCacheBytes });
}

internal sealed class DesktopApp : App
{
	public override void OnFrameworkInitializationCompleted()
	{
		if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
			desktop.MainWindow = CreateWindow(desktop.Args ?? []);

		base.OnFrameworkInitializationCompleted();
	}

	// "--sample-data" shows data in memory instead of the server; --signed-out, --slow and --offline go with it.
	// "--data <folder>" keeps the database of the local mode elsewhere.
	private static Window CreateWindow(string[] args)
	{
		var measuring = args is ["--demo", _];
		var sample = measuring || args.Contains("--sample-data");
		var offlineOnly = !sample && ClientConfig.IsOfflineOnly(AppContext.BaseDirectory);

		IErrorLog log = measuring ? new NullErrorLog() : new FileErrorLog(FileErrorLog.DefaultFolder);

		var settingsPath = SettingsPath(args, sample, offlineOnly);
		var settings = new UiSettings(measuring ? null : settingsPath);
		var window = new Window
		{
			Title = sample ? "Vocabulary Trainer — sample data" : "Vocabulary Trainer",
			Icon = new WindowIcon(AssetLoader.Open(new Uri("avares://VocabularyTrainer.Ui/Assets/icon.ico"))),
			Width = 1360,
			Height = 850,
			WindowState = measuring ? WindowState.Normal : WindowState.Maximized,
			MinWidth = 1024,
			MinHeight = 660,
			Background = Brush.Parse("#0d1a14"),
		};

		var animator = new Animator { Instant = !measuring && !WindowsAnimations() };
		if (!sample)
		{
			var server = offlineOnly
				? null
				: ClientConfig.ApiAddress(args, AppContext.BaseDirectory);
			if (!offlineOnly && server is null && !settings.LocalMode)
			{
				window.Content = NoServerAddress(settings);
				return window;
			}

			var data = DataFolder(args);
			void Head(IServiceCollection services, IDataSource source)
			{
				services.AddSingleton(log);
				services.AddSingleton(source);
				if (OperatingSystem.IsWindowsVersionAtLeast(10, 0, 19041))
					services.AddSingleton<IReminderPlatform>(Platform(args));
			}

			var host = new ModeHost(settings, animator, server is not null, (local, source) => local
				? AppServices.BuildLocal(data, settings, services => Head(services, source))
				: AppServices.BuildForServer(server!, settings, services => Head(services, source)));
			window.Content = host;
			CatchTheUnexpected(() => host.Root, log);
			var updates = offlineOnly
				? null
				: AppUpdates.From(ClientConfig.UpdateSource(AppContext.BaseDirectory), log);
			window.Opened += async (_, _) =>
			{
				await host.StartAsync();
				if (updates is not null && await updates.DownloadAsync())
					host.Root.Session.GetRequiredService<IDialogs>().ShowInfo(Strings.UpdateReady);
			};
			window.Closed += (_, _) =>
			{
				host.Close();
				updates?.ApplyOnExit();
			};
			return window;
		}

		var backend = new FakeBackend { Latency = TimeSpan.FromMilliseconds(args.Contains("--slow") ? 1500 : measuring ? 0 : 60) };
		var services = AppServices.Build(backend, settings, items => items.AddSingleton(log));
		if (args.Contains("--signed-out"))
			services.GetRequiredService<FakeAccount>().Remembered = false;

		var root = new AppRoot(services, animator);
		window.Content = root;

		CatchTheUnexpected(() => root, log);

		window.Opened += async (_, _) =>
		{
			await root.StartAsync();
			if (args.Contains("--offline"))
				backend.Unreachable = true;
		};

		// "--demo <file>" plays the movements once, writes the frame timing and closes.
		if (args is ["--demo", var report])
		{
			// A measuring run stays off screen and leaves the focus where it is.
			window.WindowStartupLocation = WindowStartupLocation.Manual;
			window.Position = new PixelPoint(-32000, -32000);
			window.ShowActivated = false;
			window.ShowInTaskbar = false;
			window.Opened += async (_, _) =>
			{
				await Demo.PlayAsync(root);
				await File.WriteAllTextAsync(report, root.Table!.FrameReport);
				window.Close();
			};
		}

		return window;
	}

	internal static string SettingsPath(string[] args, bool sample, bool offlineOnly)
	{
		var at = Array.IndexOf(args, "--settings");
		if (at >= 0 && at + 1 < args.Length)
			return args[at + 1];
		if (offlineOnly)
			return UiSettings.OfflinePath;
		return sample ? UiSettings.SamplePath : UiSettings.DefaultPath;
	}

	[SupportedOSPlatform("windows10.0.19041.0")]
	internal static WindowsReminders Platform(string[] args)
	{
		List<string> kept = [];
		foreach (var name in (string[])["--api", "--data", "--settings"])
		{
			var at = Array.IndexOf(args, name);
			if (at >= 0 && at + 1 < args.Length)
				// The task starts elsewhere, so a relative path would name another place.
				kept.AddRange([name, name == "--api" ? args[at + 1] : Path.GetFullPath(args[at + 1])]);
		}

		return new WindowsReminders(Environment.ProcessPath!, kept, Path.GetDirectoryName(UiSettings.DefaultPath)!);
	}

	internal static string DataFolder(string[] args)
	{
		var at = Array.IndexOf(args, "--data");
		return at >= 0 && at + 1 < args.Length ? args[at + 1] : Client.Local.DependencyInjection.DefaultDataFolder;
	}

	// Sample data must never stand in for a server that is not configured.
	private static TextBlock NoServerAddress(UiSettings settings)
	{
		ShellViewModel.ApplyLanguage(settings);
		return new TextBlock
		{
			Text = string.Format(Strings.ServerAddressMissing, Path.Combine(AppContext.BaseDirectory, ClientConfig.FileName)),
			Foreground = Brushes.White,
			FontSize = 16,
			TextWrapping = TextWrapping.Wrap,
			TextAlignment = TextAlignment.Center,
			VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
			Margin = new Thickness(40),
		};
	}

	// A failure nothing caught is written down and shown, and the window stays open.
	private static void CatchTheUnexpected(Func<AppRoot> root, IErrorLog log)
	{
		AppDomain.CurrentDomain.UnhandledException += (_, e) =>
		{
			if (e.ExceptionObject is Exception exception)
				log.Write(exception);
		};
		TaskScheduler.UnobservedTaskException += (_, e) => log.Write(e.Exception);
		Dispatcher.UIThread.UnhandledException += (_, e) =>
		{
			log.Write(e.Exception);
			root().Session.GetRequiredService<IDialogs>().ShowError(string.Format(Strings.UnexpectedError, e.Exception.Message));
			e.Handled = true;
		};
	}

	// Motion is off when Windows animation effects are off.
	private static bool WindowsAnimations()
	{
		const int ClientAreaAnimation = 0x1042;
		return !OperatingSystem.IsWindows() || !SystemParametersInfo(ClientAreaAnimation, 0, out var enabled, 0) || enabled;
	}

	[DllImport("user32.dll", EntryPoint = "SystemParametersInfoW")]
	private static extern bool SystemParametersInfo(int action, int parameter, [MarshalAs(UnmanagedType.Bool)] out bool value, int flags);
}
