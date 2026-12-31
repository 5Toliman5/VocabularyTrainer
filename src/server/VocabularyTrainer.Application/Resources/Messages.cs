using System.Globalization;
using System.Resources;
using System.Runtime.CompilerServices;

namespace VocabularyTrainer.Application.Resources
{
	// Texts in the language of CultureInfo.CurrentUICulture; English is the fallback.
	public static class Messages
	{
		private static readonly ResourceManager Manager = new("VocabularyTrainer.Application.Resources.Messages", typeof(Messages).Assembly);

		public static string InvalidReminderSettings => Get();
		public static string InvalidDueForecast => Get();
		public static string InvalidCredentials => Get();
		public static string SessionExpired => Get();
		public static string AccountBlocked => Get();
		public static string UseRegistrationOrReset => Get();
		public static string UnsupportedChannel => Get();
		public static string AccountExists => Get();
		public static string UnsupportedProvider => Get();
		public static string InvalidCode => Get();
		public static string UserNotFound => Get();
		public static string WrongCurrentPassword => Get();
		public static string DeletionNeedsConfirmation => Get();
		public static string NoEmailForCode => Get();
		public static string PasswordTooShort => Get();
		public static string PasswordTooLong => Get();
		public static string NameRequired => Get();
		public static string NameTooLong => Get();
		public static string ClientTypeRequired => Get();
		public static string ClientTypeTooLong => Get();
		public static string DeviceNameTooLong => Get();
		public static string InvalidTarget => Get();
		public static string TooManyCodes => Get();
		public static string CodeRequired => Get();
		public static string TooManyAttempts => Get();
		public static string AlreadyLinked => Get();
		public static string IdentityNotFound => Get();
		public static string LastIdentity => Get();
		public static string DictionaryExists => Get();
		public static string DictionaryNotFound => Get();
		public static string LastDictionary => Get();
		public static string InvalidDictionaryDetails => Get();
		public static string UnknownAlgorithm => Get();
		public static string InvalidTrainingLimit => Get();
		public static string EmptyReviewId => Get();
		public static string AlgorithmUnavailable => Get();
		public static string UnsupportedGrade => Get();
		public static string UnknownTarget => Get();
		public static string TargetUnavailable => Get();
		public static string ReviewConflict => Get();
		public static string ReviewNotFound => Get();
		public static string UndoUnavailable => Get();
		public static string WordExists => Get();
		public static string WordNotFound => Get();
		public static string WordStale => Get();
		public static string VersionRequired => Get();
		public static string InvalidWordLength => Get();
		public static string InvalidEntry => Get();
		public static string TranslationRequired => Get();
		public static string InvalidWord => Get();
		public static string ServerErrorTitle => Get();
		public static string ServerErrorDetail => Get();
		public static string EmailSubject => Get();
		public static string EmailIntro => Get();
		public static string EmailRegister => Get();
		public static string EmailResetPassword => Get();
		public static string EmailLinkIdentity => Get();
		public static string EmailDeleteAccount => Get();
		public static string EmailConfirm => Get();
		public static string EmailExpiry => Get();
		public static string EmailIgnore => Get();

		private static string Get([CallerMemberName] string key = "") =>
			Manager.GetString(key, CultureInfo.CurrentUICulture)
				?? throw new InvalidOperationException($"Missing message resource '{key}'.");
	}
}
