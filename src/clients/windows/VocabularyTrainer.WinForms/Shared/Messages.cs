namespace VocabularyTrainer.WinForms.Shared
{
	internal static class Messages
	{
		public static void ShowError(string message) =>
			MessageBox.Show(message, Constants.ErrorCaption, MessageBoxButtons.OK, MessageBoxIcon.Error);

		public static void ShowInfo(string message) =>
			MessageBox.Show(message, Constants.InfoCaption, MessageBoxButtons.OK, MessageBoxIcon.Information);
	}
}
