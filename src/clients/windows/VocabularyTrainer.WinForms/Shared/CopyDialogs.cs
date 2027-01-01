namespace VocabularyTrainer.WinForms.Shared
{
	// The file dialogs for copies of the database. Null when the user gives up.
	internal static class CopyDialogs
	{
		public static string? Save(IWin32Window? owner)
		{
			using var dialog = new SaveFileDialog
			{
				Title = Constants.SaveCopy,
				Filter = Constants.CopyFileFilter,
				DefaultExt = "db",
				FileName = $"vocabulary-{DateTime.Now:yyyy-MM-dd}.db"
			};

			return dialog.ShowDialog(owner) == DialogResult.OK ? dialog.FileName : null;
		}

		public static string? Open(IWin32Window? owner)
		{
			using var dialog = new OpenFileDialog { Title = Constants.RestoreCopy, Filter = Constants.CopyFileFilter };

			return dialog.ShowDialog(owner) == DialogResult.OK ? dialog.FileName : null;
		}
	}
}
