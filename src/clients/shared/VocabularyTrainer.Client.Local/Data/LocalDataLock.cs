using VocabularyTrainer.Client.Core.Services;

namespace VocabularyTrainer.Client.Local.Data
{
	// A file beside the database: everyone who uses the database holds it shared,
	// whoever upgrades or replaces the database holds it alone.
	internal static class LocalDataLock
	{
		public static readonly TimeSpan Patience = TimeSpan.FromSeconds(5);
		public static readonly TimeSpan Pause = TimeSpan.FromMilliseconds(100);

		public static Task<FileStream> SharedAsync(string path) => AcquireAsync(path, FileAccess.Read, FileShare.Read);

		public static Task<FileStream> AloneAsync(string path) => AcquireAsync(path, FileAccess.ReadWrite, FileShare.None);

		// Null when somebody else holds the lock.
		public static FileStream? TryAlone(string path)
		{
			try
			{
				return new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
			}
			catch (IOException)
			{
				return null;
			}
		}

		private static async Task<FileStream> AcquireAsync(string path, FileAccess access, FileShare share)
		{
			var deadline = DateTime.UtcNow + Patience;

			while (true)
			{
				try
				{
					return new FileStream(path, FileMode.OpenOrCreate, access, share);
				}
				catch (IOException ex)
				{
					if (DateTime.UtcNow >= deadline) throw new LocalDataException(LocalDataError.InUse, ex);
				}

				await Task.Delay(Pause);
			}
		}
	}
}
