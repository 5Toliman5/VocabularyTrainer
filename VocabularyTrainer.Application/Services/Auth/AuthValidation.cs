using VocabularyTrainer.Application.Resources;
using Common;
using Common.Wrappers;
using VocabularyTrainer.Domain.Models.Auth;

namespace VocabularyTrainer.Application.Services.Auth
{
	internal static class AuthValidation
	{
		public const int MinPasswordLength = 8;
		public const int MaxPasswordLength = 128;
		public const int MaxDisplayNameLength = ValidationLimits.DisplayNameLength;
		public const int MaxClientTypeLength = 20;
		public const int MaxDeviceNameLength = 128;

		public static Result ValidatePassword(string password)
		{
			if (string.IsNullOrEmpty(password) || password.Length < MinPasswordLength)
			{
				return Result.Failure(
					string.Format(Messages.PasswordTooShort, MinPasswordLength),
					ResultErrorKind.Validation
				);
			}

			if (password.Length > MaxPasswordLength)
			{
				return Result.Failure(
					string.Format(Messages.PasswordTooLong, MaxPasswordLength),
					ResultErrorKind.Validation
				);
			}

			return Result.Success();
		}

		public static Result ValidateDisplayName(string displayName)
		{
			if (string.IsNullOrWhiteSpace(displayName))
			{
				return Result.Failure(Messages.NameRequired, ResultErrorKind.Validation);
			}

			if (displayName.Trim().Length > MaxDisplayNameLength)
			{
				return Result.Failure(
					string.Format(Messages.NameTooLong, MaxDisplayNameLength),
					ResultErrorKind.Validation
				);
			}

			return Result.Success();
		}

		public static Result ValidateClient(ClientInfo client)
		{
			if (client is null || string.IsNullOrWhiteSpace(client.ClientType))
			{
				return Result.Failure(Messages.ClientTypeRequired, ResultErrorKind.Validation);
			}

			if (client.ClientType.Length > MaxClientTypeLength)
			{
				return Result.Failure(Messages.ClientTypeTooLong, ResultErrorKind.Validation);
			}

			if (client.DeviceName is not null && client.DeviceName.Length > MaxDeviceNameLength)
			{
				return Result.Failure(Messages.DeviceNameTooLong, ResultErrorKind.Validation);
			}

			return Result.Success();
		}

		public static Result InvalidTarget(string channel)
		{
			return Result.Failure(string.Format(Messages.InvalidTarget, channel), ResultErrorKind.Validation);
		}
	}
}
