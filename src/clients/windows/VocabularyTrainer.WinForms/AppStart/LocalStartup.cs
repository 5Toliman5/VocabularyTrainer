using Microsoft.Extensions.Logging;
using VocabularyTrainer.Client.Core.Services;
using VocabularyTrainer.WinForms.Shared;

namespace VocabularyTrainer.WinForms.AppStart
{
	internal enum StartupChoice
	{
		Retry,
		Restore,
		Close
	}

	// What can be asked before there is a main window.
	internal interface IStartupPrompt
	{
		StartupChoice Ask(string reason, string databasePath);

		// The copy to restore, once the user has confirmed it; null to go back.
		string? PickCopy();

		void ShowError(string message);
	}

	// Creates or upgrades the database before the window opens; a failure is never passed over.
	internal sealed class LocalStartup(IAccountClient account, ILocalData data, IStartupPrompt prompt, ILogger<LocalStartup> logger)
	{
		// False means the application should exit.
		public bool Open()
		{
			while (true)
			{
				try
				{
					// Task.Run: no UI SynchronizationContext to deadlock on before the message loop starts.
					Task.Run(account.TryRestoreSessionAsync).GetAwaiter().GetResult();

					return true;
				}
				catch (LocalDataException ex)
				{
					logger.LogError(ex, "The local database could not be opened");

					var choice = prompt.Ask(LocalDataMessages.Of(ex), data.DatabasePath);

					if (choice == StartupChoice.Close) return false;
					if (choice == StartupChoice.Restore) Restore();
				}
			}
		}

		private void Restore()
		{
			if (prompt.PickCopy() is not { } path) return;

			try
			{
				Task.Run(() => data.RestoreAsync(path)).GetAwaiter().GetResult();
			}
			catch (LocalDataException ex)
			{
				logger.LogError(ex, "The copy could not be restored");
				prompt.ShowError(LocalDataMessages.Of(ex));
			}
		}
	}
}
