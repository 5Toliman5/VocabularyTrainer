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
		void ShowDatabasePath(string path);

		// Everything is read anew, for example after the database was replaced.
		void RestartApplication();
	}
}
