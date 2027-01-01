using VocabularyTrainer.Client.Core.Services;
using VocabularyTrainer.Presentation.Resources;

namespace VocabularyTrainer.Presentation;

/// <summary>Copies of the local database, and the way back to an account.</summary>
public sealed class DataViewModel(ILocalData data, ActionRunner runner, IDialogs dialogs, IFilePicker files, IDataSource source)
{
	public string DatabasePath => data.DatabasePath;

	public bool CanUseAccount => source.CanUseServer;

	public Task SaveCopyAsync() => runner.RunAsync(async () =>
	{
		if (await files.SaveAsync(Strings.SaveCopy, $"vocabulary-{DateTime.Now:yyyy-MM-dd}.db") is not { } path)
			return;

		await data.BackupAsync(path);
		dialogs.ShowInfo(Strings.CopySaved);
	});

	public Task RestoreAsync() => runner.RunAsync(async () =>
	{
		if (await files.OpenAsync(Strings.RestoreCopy) is not { } path)
			return;
		if (!await dialogs.ConfirmAsync(Strings.ConfirmAction, Strings.RestoreConfirmation, Strings.RestoreAction))
			return;

		await data.RestoreAsync(path);
		// Everything on screen belonged to the replaced database.
		source.Open(local: true, Strings.CopyRestored);
	});

	public void Retry() => source.Open(local: true);

	public void UseAccount() => source.Open(local: false);
}
