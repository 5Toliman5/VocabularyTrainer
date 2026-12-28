using VocabularyTrainer.Client.Core.Services;
using VocabularyTrainer.ApiClient.Auth;
using VocabularyTrainer.WinForms.Features.Login;
using VocabularyTrainer.WinForms.Shared;

namespace VocabularyTrainer.WinForms.AppStart
{
	// Silent sign-in with the stored refresh token first; the login dialog only when that is not possible.
	internal sealed class ServerSignIn(IAccountClient accountClient, LoginFormPresenter loginForm) : IStartupSignIn
	{
		public bool SignIn()
		{
			// Task.Run: no UI SynchronizationContext to deadlock on before the message loop starts.
			while (true)
			{
				var restored = Task.Run(accountClient.TryRestoreSessionAsync).GetAwaiter().GetResult();

				if (restored) return true;
				if (!accountClient.RestoreUnavailable) break;

				var choice = MessageBox.Show(
					Constants.RetryRestore,
					Constants.InfoCaption,
					MessageBoxButtons.RetryCancel,
					MessageBoxIcon.Warning
				);

				if (choice == DialogResult.Cancel) break;
			}

			return loginForm.ShowModal(null);
		}
	}
}
