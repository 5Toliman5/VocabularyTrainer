using System.Reflection;
using Avalonia.Controls;
using Avalonia.Layout;
using VocabularyTrainer.Presentation;
using VocabularyTrainer.Presentation.Resources;
using VocabularyTrainer.Presentation.Settings;

namespace VocabularyTrainer.Ui.Views;

/// <summary>The panels of the settings pages.</summary>
internal static class PageCards
{
	public static Control Card(string title, params Control[] content) =>
		Widgets.Panel(Widgets.Column(12, [Widgets.Heading(title, 20), .. content]), 18);

	public static Button Right(Button button)
	{
		button.HorizontalAlignment = HorizontalAlignment.Right;
		return button;
	}

	/// <summary>What this computer remembers, whatever the words are kept in.</summary>
	public static Control Preferences(UiSettings settings)
	{
		var confirm = Tick(Strings.ConfirmWordDeletion, !settings.SkipDeleteConfirmation, value => settings.SkipDeleteConfirmation = !value);
		var sounds = Tick(Strings.Sounds, settings.Sounds, value => settings.Sounds = value);
		var defaultLanguage = LanguageInput.Create(settings.DefaultDeckLanguage, code => settings.DefaultDeckLanguage = code);
		Widgets.Tip(defaultLanguage, Strings.DefaultDeckLanguageHint);
		var nativeLanguage = LanguageInput.Create(settings.NativeLanguage, code => settings.NativeLanguage = code);
		Widgets.Tip(nativeLanguage, Strings.NativeLanguageHint);

		var version = Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "";
		return Card(Strings.Preferences,
			confirm,
			sounds,
			Widgets.Field(Strings.NativeLanguage, nativeLanguage),
			Widgets.Muted(Strings.NativeLanguageHint, 12, wrap: true),
			Widgets.Field(Strings.DefaultDeckLanguage, defaultLanguage),
			Widgets.Muted(Strings.DefaultDeckLanguageHint, 12, wrap: true),
			Widgets.Muted(string.Format(Strings.AppVersion, version)));
	}

	private static CheckBox Tick(string text, bool value, Action<bool> changed)
	{
		var box = new CheckBox { Content = Widgets.Text(text, wrap: true), IsChecked = value };
		box.IsCheckedChanged += (_, _) => changed(box.IsChecked == true);
		return box;
	}
}
