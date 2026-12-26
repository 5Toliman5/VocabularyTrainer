using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.Themes.Fluent;
using Microsoft.Extensions.DependencyInjection;
using VocabularyTrainer.Desktop.Fakes;
using VocabularyTrainer.Desktop.Presentation;
using VocabularyTrainer.Desktop.Resources;
using VocabularyTrainer.Desktop.Settings;
using VocabularyTrainer.Desktop.Training;
using VocabularyTrainer.Desktop.Views;

namespace VocabularyTrainer.Desktop;

internal static class Program
{
	[STAThread]
	public static void Main(string[] args) => BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);

	public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>().UsePlatformDetect();
}

public sealed class App : Application
{
	public override void Initialize()
	{
		Styles.Add(new FluentTheme());
		RequestedThemeVariant = ThemeVariant.Dark;
	}

	public override void OnFrameworkInitializationCompleted()
	{
		if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
			desktop.MainWindow = CreateWindow(desktop.Args ?? []);

		base.OnFrameworkInitializationCompleted();
	}

	// Demo switches: --signed-out starts on the sign-in screen, --slow and --offline show loading and failures.
	private static Window CreateWindow(string[] args)
	{
		var measuring = args is ["--demo", _];
		var backend = new FakeBackend { Latency = TimeSpan.FromMilliseconds(args.Contains("--slow") ? 1500 : measuring ? 0 : 60) };
		var settings = new UiSettings(measuring ? null : UiSettings.DefaultPath);
		var services = AppServices.Build(backend, settings);
		if (args.Contains("--signed-out"))
			services.GetRequiredService<FakeAccount>().Remembered = false;

		if (!measuring)
			ErrorLog.Folder = ErrorLog.DefaultFolder;

		var animator = new Animator { Instant = !measuring && !WindowsAnimations() };
		var root = new AppRoot(services, animator);
		var window = new Window
		{
			Title = "Vocabulary Club",
			Icon = new WindowIcon(AssetLoader.Open(new Uri("avares://VocabularyTrainer.Desktop/Assets/icon.ico"))),
			Width = 1360,
			Height = 850,
			MinWidth = 1024,
			MinHeight = 660,
			Background = Brush.Parse("#0d1a14"),
			Content = root,
		};

		CatchTheUnexpected(root);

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

	// A failure nothing caught is written down and shown, and the window stays open.
	private static void CatchTheUnexpected(AppRoot root)
	{
		AppDomain.CurrentDomain.UnhandledException += (_, e) =>
		{
			if (e.ExceptionObject is Exception exception)
				ErrorLog.Write(exception);
		};
		TaskScheduler.UnobservedTaskException += (_, e) => ErrorLog.Write(e.Exception);
		Dispatcher.UIThread.UnhandledException += (_, e) =>
		{
			ErrorLog.Write(e.Exception);
			root.Session.GetRequiredService<IDialogs>().ShowError(string.Format(Strings.UnexpectedError, e.Exception.Message));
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
