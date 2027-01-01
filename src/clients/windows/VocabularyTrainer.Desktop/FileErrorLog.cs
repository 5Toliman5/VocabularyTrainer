using VocabularyTrainer.Presentation;

namespace VocabularyTrainer.Desktop;

public sealed class FileErrorLog(string folder) : IErrorLog
{
	private readonly Lock _gate = new();

	public static string DefaultFolder => Path.Combine(
		Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "VocabularyTrainer.Desktop", "logs");

	public void Write(Exception exception)
	{
		try
		{
			lock (_gate)
			{
				Directory.CreateDirectory(folder);
				File.AppendAllText(Path.Combine(folder, $"errors-{DateTime.Now:yyyyMMdd}.log"),
					$"{DateTime.Now:HH:mm:ss} {exception}{Environment.NewLine}");
			}
		}
		catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
		{
			// A full or locked disk loses the note, not the app.
		}
	}
}
