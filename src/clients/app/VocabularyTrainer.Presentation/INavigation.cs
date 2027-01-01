namespace VocabularyTrainer.Presentation;

public enum AppPage { Training, Decks, Words, Appearance, Account, Data }

public interface INavigation
{
	void GoTo(AppPage page);

	/// <summary>Back to the sign-in screen with everything of the last user forgotten.</summary>
	/// <param name="reason">Shown there; null when the user asked to sign out.</param>
	void SignedOut(string? reason = null);
}
