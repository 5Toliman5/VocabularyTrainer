namespace VocabularyTrainer.WinForms.Features.Data
{
	public interface IDataView
	{
		event EventHandler? SaveCopyRequested;
		event EventHandler? RestoreRequested;

		// Null when the user gives up.
		string? AskCopyTarget();
		string? AskCopySource();
	}
}
