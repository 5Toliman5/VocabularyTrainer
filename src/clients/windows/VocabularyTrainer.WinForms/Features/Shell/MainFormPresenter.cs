using VocabularyTrainer.Client.Core.Services;
using VocabularyTrainer.WinForms.Features.Data;
using VocabularyTrainer.WinForms.Features.Decks;
using VocabularyTrainer.WinForms.Features.Training;
using VocabularyTrainer.WinForms.Features.Words;

namespace VocabularyTrainer.WinForms.Features.Shell
{
	// Brings the page presenters to life together with the main window.
	public class MainFormPresenter
	{
		public MainFormPresenter(
			IShellView shell,
			IAccountClient accountClient,
			ILocalData localData,
			TrainingPresenter training,
			DecksPresenter decks,
			AddCardPresenter addCard,
			MyWordsPresenter myWords,
			DataPresenter data)
		{
			// The presenter is only created after the database was opened.
			var user = accountClient.CurrentUser ?? throw new InvalidOperationException("The database is not open.");
			shell.SetCurrentUser(user);
			shell.ShowDatabasePath(localData.DatabasePath);
		}
	}
}
