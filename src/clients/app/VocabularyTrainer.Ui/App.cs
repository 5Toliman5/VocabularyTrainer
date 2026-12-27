using Avalonia;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using VocabularyTrainer.Ui.Views;

namespace VocabularyTrainer.Ui;

/// <summary>What the application is on every platform. A platform head derives from it and supplies the window or view.</summary>
public class App : Application
{
	// Avalonia's 28 MB holds not even one table (31 MB decoded): it would go to the video card again on every frame.
	public const long GpuCacheBytes = 256L << 20;

	public override void Initialize()
	{
		Styles.Add(new FluentTheme());
		RequestedThemeVariant = ThemeVariant.Dark;
		TrimmedText.Watch();
	}
}
