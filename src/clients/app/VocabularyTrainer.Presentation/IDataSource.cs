namespace VocabularyTrainer.Presentation;

/// <summary>Where the words come from. A head that offers a choice registers it; with sample data there is none.</summary>
public interface IDataSource
{
	/// <summary>False when no server is configured.</summary>
	bool CanUseServer { get; }

	/// <summary>Starts the application anew over the database of this computer or over the server.</summary>
	/// <param name="note">Shown once the new screens are up.</param>
	void Open(bool local, string? note = null);
}
