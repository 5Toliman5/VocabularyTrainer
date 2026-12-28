namespace VocabularyTrainer.Client.Core.Services
{
	public enum LocalDataError
	{
		// The disk or the database refused; the inner exception says why.
		Failed,
		Busy,
		// Another instance or client keeps the database open while it has to be replaced or upgraded.
		InUse,
		Damaged,
		// Created by a newer version of the application.
		Newer,
		// A file that is not a database of this application.
		Foreign,
		NotFound
	}

	// Clients word each error in their own languages; the message here is for logs.
	public sealed class LocalDataException(LocalDataError error, Exception? inner = null)
		: Exception($"Local data: {error}.", inner)
	{
		public LocalDataError Error { get; } = error;
	}
}
