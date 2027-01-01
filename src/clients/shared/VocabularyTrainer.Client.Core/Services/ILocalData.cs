namespace VocabularyTrainer.Client.Core.Services
{
	// The database of the local mode. Failures are LocalDataException.
	public interface ILocalData
	{
		string DatabasePath { get; }

		Task BackupAsync(string targetPath);

		// Replaces the database with a copy; the current one is saved beside it first.
		Task RestoreAsync(string sourcePath);
	}
}
