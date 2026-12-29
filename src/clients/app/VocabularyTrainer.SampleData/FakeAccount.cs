using VocabularyTrainer.Client.Core.Services;
using Common.Wrappers;
using VocabularyTrainer.ApiClient.Auth;
using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.Client.Core.Models.Auth;
using VocabularyTrainer.Presentation;
using VocabularyTrainer.Presentation.Resources;

namespace VocabularyTrainer.SampleData;

/// <summary>Accepts any sign-in; the code "from the letter" is fixed. No password is kept.</summary>
public sealed class FakeAccount(FakeBackend backend) : IAccountClient, IAccountSettingsClient, IDemoHint
{
	public const string Code = "123456";
	private const string DemoEmail = "demo@vocabulary.club";

	private readonly List<UserIdentityDto> _identities =
	[
		new(1, IdentityProviders.Email, DemoEmail, new DateTime(2026, 3, 14, 9, 0, 0, DateTimeKind.Utc), DateTime.UtcNow.AddHours(-2)),
		new(2, IdentityProviders.Telegram, "@demo_player", new DateTime(2026, 7, 2, 18, 30, 0, DateTimeKind.Utc), null),
	];
	private string _name = "Alex";

	/// <summary>False starts the application on the sign-in screen.</summary>
	public bool Remembered { get; set; } = true;

	public UserModel? CurrentUser { get; private set; }
	public bool RestoreUnavailable { get; private set; }

	public string Text => string.Format(Strings.DemoHint, Code);

	public async Task<bool> TryRestoreSessionAsync()
	{
		RestoreUnavailable = false;
		try
		{
			await backend.CallAsync();
		}
		catch (HttpRequestException)
		{
			RestoreUnavailable = true;
			return false;
		}

		if (Remembered)
			SignIn();
		return Remembered;
	}

	public async Task<Result> LoginAsync(string login, string password)
	{
		await backend.CallAsync();
		if (string.IsNullOrWhiteSpace(login) || password.Length == 0)
			return Result.Failure(Strings.LoginAndPasswordRequired, ResultErrorKind.Unauthorized);

		SignIn();
		return Result.Success();
	}

	public Task<Result> LoginExternalAsync(string provider, string credential, string? displayNameHint = null) => LoginAsync(provider, credential);

	public async Task<Result> SendRegistrationCodeAsync(string email)
	{
		await backend.CallAsync();
		if (!IsEmail(email))
			return Invalid(Strings.InvalidEmail);
		return HasEmail(email)
			? Result.Failure(Strings.EmailTaken, ResultErrorKind.Conflict)
			: Result.Success();
	}

	public async Task<Result> RegisterAsync(string email, string code, string password, string displayName)
	{
		await backend.CallAsync();
		if (code != Code)
			return Invalid(Strings.WrongCode);
		if (password.Length < 8)
			return Invalid(Strings.PasswordTooShort);

		_identities.Clear();
		_identities.Add(new UserIdentityDto(1, IdentityProviders.Email, email.Trim(), backend.Now(), backend.Now()));
		_name = displayName.Trim();
		SignIn();
		return Result.Success();
	}

	public async Task<Result> SendPasswordResetCodeAsync(string email)
	{
		await backend.CallAsync();
		return IsEmail(email) ? Result.Success() : Invalid(Strings.InvalidEmail);
	}

	public async Task<Result> ResetPasswordAsync(string email, string code, string newPassword)
	{
		await backend.CallAsync();
		if (code != Code)
			return Invalid(Strings.WrongCode);
		return newPassword.Length < 8 ? Invalid(Strings.PasswordTooShort) : Result.Success();
	}

	public async Task LogoutAsync()
	{
		await backend.CallAsync();
		SignOut();
	}

	public async Task<List<UserIdentityDto>> GetIdentitiesAsync()
	{
		await backend.CallAsync();
		return [.. _identities];
	}

	public async Task<Result> UpdateDisplayNameAsync(string displayName)
	{
		await backend.CallAsync();
		var name = displayName.Trim();
		if (name.Length == 0 || name.Length > Common.ValidationLimits.DisplayNameLength)
			return Invalid(Strings.DisplayNameRequired);

		_name = name;
		SignIn();
		return Result.Success();
	}

	public async Task<Result> ChangePasswordAsync(string currentPassword, string newPassword)
	{
		await backend.CallAsync();
		if (currentPassword.Length == 0)
			return Invalid(Strings.CurrentPasswordWrong);
		return newPassword.Length < 8 ? Invalid(Strings.PasswordTooShort) : Result.Success();
	}

	public async Task<Result> SendLinkEmailCodeAsync(string email)
	{
		await backend.CallAsync();
		if (!IsEmail(email))
			return Invalid(Strings.InvalidEmail);
		return HasEmail(email) ? Result.Failure(Strings.EmailTaken, ResultErrorKind.Conflict) : Result.Success();
	}

	public async Task<Result> LinkEmailAsync(string email, string code)
	{
		await backend.CallAsync();
		if (code != Code)
			return Invalid(Strings.WrongCode);
		if (HasEmail(email))
			return Result.Failure(Strings.EmailTaken, ResultErrorKind.Conflict);

		var id = _identities.Count == 0 ? 1 : _identities.Max(item => item.Id) + 1;
		_identities.Add(new UserIdentityDto(id, IdentityProviders.Email, email.Trim(), backend.Now(), null));
		return Result.Success();
	}

	public async Task<Result> UnlinkIdentityAsync(int identityId)
	{
		await backend.CallAsync();
		if (_identities.Count <= 1)
			return Result.Failure(Strings.LastIdentity, ResultErrorKind.Conflict);

		return _identities.RemoveAll(item => item.Id == identityId) > 0
			? Result.Success()
			: Result.Failure(Strings.SelectSignInMethod, ResultErrorKind.NotFound);
	}

	public async Task SignOutEverywhereAsync()
	{
		await backend.CallAsync();
		SignOut();
	}

	public async Task<Result> SendAccountDeletionCodeAsync()
	{
		await backend.CallAsync();
		return Result.Success();
	}

	public async Task<Result> DeleteAccountAsync(string password, string code)
	{
		await backend.CallAsync();
		if (password.Length == 0 && code != Code)
			return Invalid(code.Length == 0 ? Strings.DeletionNeedsConfirmation : Strings.WrongCode);

		SignOut();
		return Result.Success();
	}

	private void SignIn() => CurrentUser = new UserModel(1, _name);

	private void SignOut()
	{
		Remembered = false;
		CurrentUser = null;
	}

	private bool HasEmail(string email) =>
		_identities.Any(item => item.Provider == IdentityProviders.Email && string.Equals(item.ProviderKey, email.Trim(), StringComparison.OrdinalIgnoreCase));

	private static bool IsEmail(string email) => email.Trim() is var value && value.IndexOf('@') is > 0 and var at && at < value.Length - 1;

	private static Result Invalid(string message) => Result.Failure(message, ResultErrorKind.Validation);
}
