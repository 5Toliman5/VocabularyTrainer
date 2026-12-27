using VocabularyTrainer.Client.Core.Models;

namespace VocabularyTrainer.WinForms.Features.Shell
{
	// What every presenter may ask of the main window as a whole.
	public interface IShellView
	{
		void ShowError(string message);
		void ShowInfo(string message);
		bool Confirm(string message);
		void SetBusy(bool busy);
		void LoadDictionaries(IReadOnlyList<DictionaryDto> dictionaries);
		void SetCurrentUser(UserModel user);

		// Restarting the process sends the user back through the startup sign-in flow.
		void RestartApplication();
	}
}
