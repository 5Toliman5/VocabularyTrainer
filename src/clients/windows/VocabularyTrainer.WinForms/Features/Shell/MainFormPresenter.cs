using VocabularyTrainer.Client.Core.Services;
using VocabularyTrainer.ApiClient.Auth;
using VocabularyTrainer.WinForms.Features.Account;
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
