using Avalonia;
using Avalonia.Controls;
using VocabularyTrainer.Presentation;
using VocabularyTrainer.Presentation.Resources;

namespace VocabularyTrainer.Ui.Views;

/// <summary>What the account page is in the local mode: copies of the words and the way to an account.</summary>
internal sealed class DataView : UserControl
{
	public DataView(DataViewModel model, ShellViewModel shell, RemindersViewModel reminders)
	{
		var copy = PageCards.Card(Strings.CopyHeading,
			Widgets.Muted(Strings.CopyDescription, wrap: true),
			Widgets.Muted(string.Format(Strings.DatabaseFile, model.DatabasePath), 12, wrap: true),
			PageCards.Right(Widgets.Tip(Widgets.Button(Strings.SaveCopy, () => _ = model.SaveCopyAsync(), ButtonKind.Primary), Strings.SaveCopyHint)));

		var restore = PageCards.Card(Strings.RestoreHeading,
			Widgets.Muted(Strings.RestoreDescription, wrap: true),
			PageCards.Right(Widgets.Tip(Widgets.Button(Strings.RestoreCopy, () => _ = model.RestoreAsync()), Strings.RestoreCopyHint)));

		var account = PageCards.Card(Strings.ServerAccountHeading,
			Widgets.Muted(Strings.ServerAccountDescription, wrap: true),
			PageCards.Right(Widgets.Tip(Widgets.Button(Strings.UseAccount, model.UseAccount), Strings.UseAccountHint)));
		account.IsVisible = model.CanUseAccount;

		var columns = Widgets.Columns("*,*,*", 16,
			Widgets.Column(16, copy, restore),
			Widgets.Column(16, PageCards.Preferences(shell.Settings), new RemindersCard(reminders)),
			Widgets.Column(16, account));
		var page = Widgets.Column(16, Widgets.Heading(Strings.DataPage), columns);
		page.Margin = new Thickness(28, 24);
		page.MaxWidth = 1180;
		Content = new ScrollViewer { Content = page };
	}
}
