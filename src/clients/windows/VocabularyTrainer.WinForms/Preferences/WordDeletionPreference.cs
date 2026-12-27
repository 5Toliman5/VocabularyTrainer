namespace VocabularyTrainer.WinForms.Preferences
{
	internal sealed class WordDeletionPreference
	{
		private readonly string _directory;
		private int? _userId;

		public bool SkipConfirmation { get; private set; }

		public event EventHandler? Changed;

		public WordDeletionPreference() : this(Path.Combine(
			Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
			"VocabularyTrainer", "preferences"
		))
		{
		}

		internal WordDeletionPreference(string directory) => _directory = directory;

		public void Load(int userId)
		{
			if (_userId == userId) return;

			_userId = userId;
			SkipConfirmation = false;
			try
			{
				var path = GetPath(userId);
				if (File.Exists(path) && bool.TryParse(File.ReadAllText(path), out var skip)) SkipConfirmation = skip;
			}
			catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
			{
				SkipConfirmation = false;
			}
		}

		public bool SetSkip(bool skip)
		{
			if (SkipConfirmation == skip) return true;

			if (!_userId.HasValue) return false;

			try
			{
				Directory.CreateDirectory(_directory);
				File.WriteAllText(GetPath(_userId.Value), skip.ToString());
				SkipConfirmation = skip;
				Changed?.Invoke(this, EventArgs.Empty);
				return true;
			}
			catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
			{
				return false;
			}
		}

		private string GetPath(int userId) => Path.Combine(_directory, $"word-delete-confirmation-{userId}.txt");
	}
}
