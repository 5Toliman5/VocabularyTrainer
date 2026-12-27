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
using VocabularyTrainer.Desktop.Session;
using VocabularyTrainer.Desktop.Settings;
using VocabularyTrainer.Desktop.Training;
using VocabularyTrainer.Desktop.Views;

namespace VocabularyTrainer.Desktop;

internal static class Program
{
	[STAThread]
	public static void Main(string[] args) => BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);

	// Avalonia's 28 MB holds not even one table (31 MB decoded): it would go to the video card again on every frame.
	public const long GpuCacheBytes = 256L << 20;

	public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>()
		.UsePlatformDetect()
		.With(new SkiaOptions { MaxGpuResourceSizeBytes = GpuCacheBytes });
}

public sealed class App : Application
{
	public override void Initialize()
	{
		Styles.Add(new FluentTheme());
		RequestedThemeVariant = ThemeVariant.Dark;
		TrimmedText.Watch();
	}

	public override void OnFrameworkInitializationCompleted()
	{
		if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
			desktop.MainWindow = CreateWindow(desktop.Args ?? []);

		base.OnFrameworkInitializationCompleted();
	}

	// "--sample-data" shows data in memory instead of the server; --signed-out, --slow and --offline go with it.
	private static Window CreateWindow(string[] args)
	{
		var measuring = args is ["--demo", _];
		var sample = measuring || args.Contains("--sample-data");

		if (!measuring)
			ErrorLog.Folder = ErrorLog.DefaultFolder;

		var settings = new UiSettings(measuring ? null : sample ? UiSettings.SamplePath : UiSettings.DefaultPath);
		var window = new Window
		{
			Title = sample ? "Vocabulary Club — sample data" : "Vocabulary Club",
			Icon = new WindowIcon(AssetLoader.Open(new Uri("avares://VocabularyTrainer.Desktop/Assets/icon.ico"))),
			Width = 1360,
			Height = 850,
			MinWidth = 1024,
			MinHeight = 660,
			Background = Brush.Parse("#0d1a14"),
		};

		FakeBackend? backend = null;
		ServiceProvider services;
		if (sample)
		{
			backend = new FakeBackend { Latency = TimeSpan.FromMilliseconds(args.Contains("--slow") ? 1500 : measuring ? 0 : 60) };
			services = AppServices.Build(backend, settings);
			if (args.Contains("--signed-out"))
				services.GetRequiredService<FakeAccount>().Remembered = false;
		}
		else if (ClientConfig.ApiAddress(args, AppContext.BaseDirectory) is { } server)
		{
			services = AppServices.BuildForServer(server, settings);
		}
		else
		{
			window.Content = NoServerAddress(settings);
			return window;
		}

		var animator = new Animator { Instant = !measuring && !WindowsAnimations() };
		var root = new AppRoot(services, animator);
		window.Content = root;

		CatchTheUnexpected(root);

		window.Opened += async (_, _) =>
		{
			await root.StartAsync();
			if (backend is not null && args.Contains("--offline"))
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
