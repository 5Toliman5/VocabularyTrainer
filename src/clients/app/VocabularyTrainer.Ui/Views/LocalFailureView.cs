using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using VocabularyTrainer.Presentation;
using VocabularyTrainer.Presentation.Resources;
using VocabularyTrainer.Ui.Styling;

namespace VocabularyTrainer.Ui.Views;

/// <summary>The local database cannot be opened: why, and what can be done about it.</summary>
internal sealed class LocalFailureView : UserControl
{
	public LocalFailureView(DataViewModel model, string reason)
	{
		var buttons = Widgets.Column(10,
			Widgets.Button(Strings.Retry, model.Retry, ButtonKind.Primary),
			Widgets.Button(Strings.RestoreCopy, () => _ = model.RestoreAsync()));
		if (model.CanUseAccount)
			buttons.Children.Add(Widgets.Button(Strings.UseAccount, model.UseAccount, ButtonKind.Quiet));
		foreach (var button in buttons.Children.OfType<Button>())
			button.HorizontalAlignment = HorizontalAlignment.Center;

		var panel = Widgets.Panel(Widgets.Column(14,
			Widgets.Heading(Strings.LocalDataHeading, 24),
			Widgets.Text(reason, 15, Look.Current.Danger, wrap: true),
			Widgets.Muted(model.DatabasePath, 12, wrap: true),
			buttons), 30);
		panel.Width = 480;
		panel.VerticalAlignment = VerticalAlignment.Center;
		panel.Margin = new Thickness(20);
		Content = new ScrollViewer { Content = panel };
	}
}
