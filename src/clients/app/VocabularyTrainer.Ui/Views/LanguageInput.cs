using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Threading;
using VocabularyTrainer.Presentation;
using VocabularyTrainer.Presentation.Resources;

namespace VocabularyTrainer.Ui.Views;

internal static class LanguageInput
{
	public static AutoCompleteBox Create(string? languageCode, Action<string?> changed)
	{
		var choices = LanguageChoice.All();
		var current = string.IsNullOrEmpty(languageCode) ? null : languageCode;
		var input = new AutoCompleteBox
		{
			ItemsSource = choices,
			Text = current is null ? "" : LanguageChoice.NameOf(current),
			FilterMode = AutoCompleteFilterMode.Contains,
			MinimumPrefixLength = 0,
			MaxDropDownHeight = 240,
			Width = 260,
			HorizontalAlignment = HorizontalAlignment.Left,
			PlaceholderText = Strings.NoLanguage,
		};

		void Set(string? code)
		{
			if (current == code) return;
			current = code;
			changed(code);
		}

		input.TextChanged += (_, _) =>
		{
			var text = input.Text ?? "";
			var choice = choices.FirstOrDefault(item => string.Equals(item.Name, text, StringComparison.CurrentCultureIgnoreCase));
			if (choice is not null || text.Length == 0)
				Set(choice?.Code);
		};
		input.SelectionChanged += (_, e) =>
		{
			if (e.AddedItems.OfType<LanguageChoice>().FirstOrDefault() is { } choice)
				Set(choice.Code);
		};
		input.LostFocus += (_, _) => Dispatcher.UIThread.Post(() =>
		{
			if (input.IsKeyboardFocusWithin || input.IsDropDownOpen) return;
			input.Text = current is null ? "" : LanguageChoice.NameOf(current);
		});
		return input;
	}
}
