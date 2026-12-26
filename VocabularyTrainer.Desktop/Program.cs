using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using VocabularyTrainer.Desktop.Training;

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

	private static Window CreateWindow(string[] args)
	{
		var table = new CasinoTable(new TrainingSession(DemoWords.Create()), new Animator());
		var window = new Window
		{
			Title = Strings.WindowTitle,
			Width = 1280,
			Height = 830,
			MinWidth = 960,
			MinHeight = 640,
			Background = Avalonia.Media.Brush.Parse("#063021"),
			Content = table,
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
				await table.PlayDemoAsync();
				await File.WriteAllTextAsync(report, table.FrameReport);
				window.Close();
			};
		}

		return window;
	}
}
