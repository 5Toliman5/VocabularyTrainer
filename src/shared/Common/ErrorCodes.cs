namespace Common
{
	// Part of the wire contract (ProblemDetails.code): installed clients branch on these values.
	public static class ErrorCodes
	{
		public static class Word
		{
			public const string NotFound = "word.not_found";
			public const string AlreadyExists = "word.already_exists";
			public const string Stale = "word.stale";
			public const string VersionRequired = "word.version_required";
			public const string InvalidValue = "word.invalid_value";
			public const string InvalidTranslation = "word.invalid_translation";
			public const string TranslationRequired = "word.translation_required";
		}

		public static class Dictionary
		{
			public const string NotFound = "dictionary.not_found";
			public const string AlreadyExists = "dictionary.already_exists";
			public const string LastRemaining = "dictionary.last_remaining";
			public const string InvalidDetails = "dictionary.invalid_details";
			public const string UnknownAlgorithm = "dictionary.unknown_algorithm";
		}

		public static class Training
		{
			public const string InvalidLimit = "training.invalid_limit";
			public const string InvalidReviewId = "training.invalid_review_id";
			public const string ReviewConflict = "training.review_conflict";
			public const string UnknownAlgorithm = "training.unknown_algorithm";
			public const string InvalidGrade = "training.invalid_grade";
			public const string ReviewNotFound = "training.review_not_found";
			public const string UndoUnavailable = "training.undo_unavailable";
			public const string InvalidTarget = "training.invalid_target";
			public const string TargetUnavailable = "training.target_unavailable";
		}

		public static class Reminders
		{
			public const string InvalidSettings = "reminders.invalid_settings";
			public const string InvalidForecast = "reminders.invalid_forecast";
		}

		public static class Auth
		{
			public const string CodeRateLimited = "auth.code_rate_limited";
			public const string Unauthorized = "auth.unauthorized";
			public const string Forbidden = "auth.forbidden";
		}
	}
}
