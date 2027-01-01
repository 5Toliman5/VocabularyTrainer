using VocabularyTrainer.Client.Core.Services;
using Microsoft.Extensions.Logging;
using VocabularyTrainer.WinForms.Shared;

namespace VocabularyTrainer.WinForms.Features.Shell
{
	// Shared by all page presenters: one user action at a time, with one way of reporting failures.
	public class ViewActionRunner(IShellView shell, ILogger<ViewActionRunner> logger)
	{
		private bool _isBusy;

		public async Task RunAsync(Func<Task> action)
		{
			if (_isBusy) return;

			try
			{
				_isBusy = true;
				shell.SetBusy(true);
				await action();
			}
			catch (LocalDataException ex)
			{
				logger.LogError(ex, "The local database failed");
				shell.ShowError(LocalDataMessages.Of(ex));
			}
			catch (Exception ex)
			{
				logger.LogError(ex, "Unexpected error");
				shell.ShowError(string.Format(Constants.UnexpectedError, ex.Message));
			}
			finally
			{
				_isBusy = false;
				shell.SetBusy(false);
			}
		}

	}
}
