using VocabularyTrainer.Ui;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Microsoft.Extensions.DependencyInjection;
using VocabularyTrainer.SampleData;
using VocabularyTrainer.Presentation.Settings;

// Avalonia's UI thread is process-wide and is set up again for each dispatched test. A test running beside it,
// even one with no screen, can take that thread over in between, so the tests run one at a time.
[assembly: Xunit.v3.Parallelization(Mode = Xunit.Sdk.ParallelMode.None)]

namespace VocabularyTrainer.Desktop.Tests;

/// <summary>The one headless Avalonia of the test process and what every UI test does with it.</summary>
public static class Headless
{
	// Avalonia can be set up only once per process, so every test shares the session.
	private static readonly HeadlessUnitTestSession Session = HeadlessUnitTestSession.StartNew(typeof(Headless));

	public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>()
		.UseSkia()
		.UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });

	public static Task Run(Func<Task> test) => Session.Dispatch(async () =>
	{
		await test();
		return true;
	}, CancellationToken.None);

	/// <summary>Lets posted work and the fades of the standard controls finish.</summary>
	public static async Task SettleAsync()
	{
		for (var i = 0; i < 10; i++)
		{
			await Task.Delay(40);
			AvaloniaHeadlessPlatform.ForceRenderTimerTick();
			Dispatcher.UIThread.RunJobs();
		}
	}

	/// <summary>Set VT_SNAPSHOTS to a folder to keep a picture of each scene.</summary>
	public static async Task SnapshotAsync(Window window, string name)
	{
		if (Environment.GetEnvironmentVariable("VT_SNAPSHOTS") is not { Length: > 0 } folder)
			return;

		await SettleAsync();
		Directory.CreateDirectory(folder);
		window.CaptureRenderedFrame()!.Save(Path.Combine(folder, $"{name}.png"), new Avalonia.Media.Imaging.PngBitmapEncoderOptions());
	}

	public static Window Show(Control content, double width = 1440, double height = 900)
	{
		var window = new Window { Width = width, Height = height, Content = content };
		window.Show();
		Dispatcher.UIThread.RunJobs();
		return window;
	}

	public static void Press(Window window, Key key) => window.KeyPress(key, RawInputModifiers.None, PhysicalKey.None, null);

	public static void Tap(Window window, Key key)
	{
		Press(window, key);
		window.KeyRelease(key, RawInputModifiers.None, PhysicalKey.None, null);
	}

	public static ServiceProvider Services(FakeBackend? backend = null, Action<IServiceCollection>? change = null) =>
		AppServices.Build(backend ?? new FakeBackend(), new UiSettings(null) { Language = AppLanguage.English }, change);
}
