namespace VocabularyTrainer.Presentation;

/// <summary>A note a demo build shows on the sign-in screen; a real client registers none.</summary>
public interface IDemoHint
{
	string Text { get; }
}

/// <summary>Questions and messages the screens put to the user. Implemented by the window.</summary>
public interface IDialogs
{
	Task<bool> ConfirmAsync(string title, string message, string action);

	/// <summary>Like <see cref="ConfirmAsync"/>, with a "do not ask again" tick.</summary>
	Task<(bool Confirmed, bool Skip)> ConfirmSkippableAsync(string title, string message, string action);

	void ShowError(string message);
	void ShowInfo(string message);
}
