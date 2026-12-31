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
		var languageChoices = LanguageChoice.All();
		var defaultLanguage = new AutoCompleteBox
		{
			ItemsSource = languageChoices,
			Text = LanguageChoice.NameOf(settings.DefaultDeckLanguage),
			FilterMode = AutoCompleteFilterMode.Contains,
			MinimumPrefixLength = 0,
			MaxDropDownHeight = 240,
			PlaceholderText = Strings.NoLanguage,
		};
		if (settings.DefaultDeckLanguage is null)
			defaultLanguage.Text = "";
		defaultLanguage.TextChanged += (_, _) =>
		{
			var text = defaultLanguage.Text ?? "";
			var choice = languageChoices.FirstOrDefault(item => string.Equals(item.Name, text, StringComparison.CurrentCultureIgnoreCase));
			if (choice is not null || text.Length == 0)
				settings.DefaultDeckLanguage = choice?.Code;
		};
		defaultLanguage.LostFocus += (_, _) => defaultLanguage.Text = settings.DefaultDeckLanguage is { } code ? LanguageChoice.NameOf(code) : "";
		Widgets.Tip(defaultLanguage, Strings.DefaultDeckLanguageHint);
		var nativeLanguage = new AutoCompleteBox
		{
			ItemsSource = languageChoices,
			Text = settings.NativeLanguage is { } native ? LanguageChoice.NameOf(native) : "",
			FilterMode = AutoCompleteFilterMode.Contains,
			MinimumPrefixLength = 0,
			MaxDropDownHeight = 240,
			PlaceholderText = Strings.NoLanguage,
		};
		nativeLanguage.TextChanged += (_, _) =>
		{
			var text = nativeLanguage.Text ?? "";
			var choice = languageChoices.FirstOrDefault(item => string.Equals(item.Name, text, StringComparison.CurrentCultureIgnoreCase));
			if (choice is not null || text.Length == 0)
				settings.NativeLanguage = choice?.Code;
		};
		nativeLanguage.LostFocus += (_, _) => nativeLanguage.Text = settings.NativeLanguage is { } code ? LanguageChoice.NameOf(code) : "";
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
