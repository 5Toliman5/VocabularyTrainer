using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Input;
using Avalonia.VisualTree;

namespace VocabularyTrainer.Desktop.Views;

/// <summary>
/// A text that does not fit its place shows itself whole on hover, on every screen and in every language.
/// Looked at when the pointer comes, because what fits depends on the window and the language.
/// </summary>
internal static class TrimmedText
{
	// Marks the hints put here, so that they go away once the text fits again.
	private static readonly AttachedProperty<bool> OursProperty =
		AvaloniaProperty.RegisterAttached<TextBlock, bool>("Ours", typeof(TrimmedText));

	private static bool _watching;

	public static void Watch()
	{
		if (_watching)
			return;

		_watching = true;
		InputElement.PointerEnteredEvent.AddClassHandler<TextBlock>((text, _) => Hint(text));
	}

	private static void Hint(TextBlock text)
	{
		if (text.GetValue(OursProperty))
		{
			text.ClearValue(ToolTip.TipProperty);
			text.SetValue(OursProperty, false);
		}

		if (ToolTip.GetTip(text) is not null || !IsCut(text))
			return;

		var whole = text.Inlines is { Count: > 0 } inlines ? string.Concat(inlines.OfType<Run>().Select(run => run.Text)) : text.Text;
		if (string.IsNullOrEmpty(whole))
			return;

		// This hint takes the place of the one of the button around it, so it carries that one along.
		var around = text.GetVisualAncestors().OfType<Control>().Select(ToolTip.GetTip).FirstOrDefault(tip => tip is not null) as string;
		ToolTip.SetTip(text, around is null || around == whole ? whole : $"{whole}\n\n{around}");
		text.SetValue(OursProperty, true);
	}

	private static bool IsCut(TextBlock text) =>
		text.TextLayout.TextLines.Any(line => line.HasCollapsed || line.Width > text.Bounds.Width + 1);
}
