using VocabularyTrainer.ApiClient.Auth;
using VocabularyTrainer.WinApp.Features.Account;
using VocabularyTrainer.WinApp.Features.Decks;
using VocabularyTrainer.WinApp.Features.Training;
using VocabularyTrainer.WinApp.Features.Words;

namespace VocabularyTrainer.WinApp.Features.Shell
{
	// Brings the page presenters to life together with the main window.
	public class MainFormPresenter
	{
		public MainFormPresenter(
			IShellView shell,
			IAccountClient accountClient,
			TrainingPresenter training,
			DecksPresenter decks,
			AddCardPresenter addCard,
			MyWordsPresenter myWords,
			AccountPresenter account)
		{
			// The presenter is only created after the startup sign-in succeeded.
			var user = accountClient.CurrentUser ?? throw new InvalidOperationException("No user is signed in.");
			shell.SetCurrentUser(user);
		}
	}
}
