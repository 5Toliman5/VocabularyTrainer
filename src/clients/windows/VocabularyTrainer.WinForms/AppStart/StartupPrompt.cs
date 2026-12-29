using VocabularyTrainer.WinForms.Shared;

namespace VocabularyTrainer.WinForms.AppStart
{
	internal sealed class StartupPrompt : IStartupPrompt
	{
		public StartupChoice Ask(string reason, string databasePath)
		{
			var retry = new TaskDialogButton(Constants.Retry);
			var restore = new TaskDialogButton(Constants.RestoreCopy);
			var close = new TaskDialogButton(Constants.CloseApplication);
			var page = new TaskDialogPage
			{
				Caption = Constants.AppTitle,
				Heading = Constants.LocalDataHeading,
				Text = $"{reason}\n\n{databasePath}",
				Icon = TaskDialogIcon.Warning,
				Buttons = { retry, restore, close },
				AllowCancel = true
			};

			var chosen = TaskDialog.ShowDialog(page);

			if (chosen == retry) return StartupChoice.Retry;

			return chosen == restore ? StartupChoice.Restore : StartupChoice.Close;
		}

		public string? PickCopy()
		{
			if (CopyDialogs.Open(null) is not { } path) return null;

			using var confirmation = new ConfirmationDialog(Constants.ConfirmCaption, Constants.RestoreConfirmation, Constants.RestoreAction);

			return confirmation.ShowDialog() == DialogResult.OK ? path : null;
		}

		public void ShowError(string message) => Messages.ShowError(message);
	}
}
