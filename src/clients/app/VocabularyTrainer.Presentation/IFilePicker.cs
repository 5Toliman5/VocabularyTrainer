namespace VocabularyTrainer.Presentation;

/// <summary>Files of the user's choosing. Implemented by the window; null means the choice was cancelled.</summary>
public interface IFilePicker
{
	Task<string?> SaveAsync(string title, string suggestedName);

	Task<string?> OpenAsync(string title);
}
