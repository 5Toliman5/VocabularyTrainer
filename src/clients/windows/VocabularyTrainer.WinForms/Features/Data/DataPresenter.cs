using VocabularyTrainer.Client.Core.Services;
using VocabularyTrainer.WinForms.Features.Shell;
using VocabularyTrainer.WinForms.Shared;

namespace VocabularyTrainer.WinForms.Features.Data
{
	// Copies of the local database.
	public class DataPresenter
	{
		private readonly IDataView _view;
		private readonly IShellView _shell;
		private readonly ILocalData _data;
		private readonly ViewActionRunner _runner;

		public DataPresenter(IDataView view, IShellView shell, ILocalData data, ViewActionRunner runner)
		{
			_view = view;
			_shell = shell;
			_data = data;
			_runner = runner;

			_view.SaveCopyRequested += OnSaveCopyRequested;
			_view.RestoreRequested += OnRestoreRequested;
		}

		private async void OnSaveCopyRequested(object? sender, EventArgs e)
		{
			await _runner.RunAsync(async () =>
			{
				if (_view.AskCopyTarget() is not { } path) return;

				await _data.BackupAsync(path);
				_shell.ShowInfo(Constants.CopySaved);
			});
		}

		private async void OnRestoreRequested(object? sender, EventArgs e)
		{
			await _runner.RunAsync(async () =>
			{
				if (_view.AskCopySource() is not { } path) return;
				if (!_shell.Confirm(Constants.RestoreConfirmation)) return;

				await _data.RestoreAsync(path);
				_shell.ShowInfo(Constants.CopyRestored);
				// Everything on screen belonged to the replaced database.
				_shell.RestartApplication();
			});
		}
	}
}
