using VocabularyTrainer.WinApp.Infrastructure;
using VocabularyTrainer.WinApp.View;

namespace VocabularyTrainer.WinApp
{
	public partial class MainForm
	{
		private readonly WordDeletionPreference _wordDeletionPreference = new();
		private CheckBox _confirmWordDeletionOption;

		public bool ConfirmWordDeletion(string word)
		{
			if (_wordDeletionPreference.SkipConfirmation) return true;

			using var dialog = new ConfirmationDialog(Constants.DeleteCardTitle, Constants.DeleteWordWarning, "Delete", word);
			if (dialog.ShowDialog(this) != DialogResult.OK) return false;

			if (dialog.SkipFutureConfirmations) SetWordDeletionPreference(true);
			return true;
		}

		public bool Confirm(string message)
		{
			using var dialog = new ConfirmationDialog(Constants.ConfirmCaption, message, Constants.ConfirmAction);
			return dialog.ShowDialog(this) == DialogResult.OK;
		}

		private void SetWordDeletionPreference(bool skip)
		{
			var saved = _wordDeletionPreference.SetSkip(skip);
			_confirmWordDeletionOption.Checked = !_wordDeletionPreference.SkipConfirmation;
			if (!saved) ShowError(Constants.PreferenceSaveFailed);
		}
	}
}
