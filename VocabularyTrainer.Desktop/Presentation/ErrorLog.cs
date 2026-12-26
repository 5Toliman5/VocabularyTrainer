namespace VocabularyTrainer.Desktop.Presentation;

/// <summary>Unexpected failures, one file a day. Writing it must never be the next failure.</summary>
public static class ErrorLog
{
	private static readonly Lock Gate = new();

	/// <summary>Null writes nothing, as in tests and measuring runs.</summary>
	public static string? Folder { get; set; }

	public static string DefaultFolder => Path.Combine(
		Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "VocabularyTrainer.Desktop", "logs");

	public static void Write(Exception exception)
	{
		if (Folder is not { } folder)
			return;

		try
		{
			lock (Gate)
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
