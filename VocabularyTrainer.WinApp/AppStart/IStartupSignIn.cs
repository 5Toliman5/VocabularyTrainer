namespace VocabularyTrainer.WinApp.AppStart
{
	internal interface IStartupSignIn
	{
		// Runs before the message loop. False means the application should exit.
		bool SignIn();
	}
}
