using VocabularyTrainer.Client.Core.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using Common.Wrappers;
using VocabularyTrainer.ApiClient.Auth;
using VocabularyTrainer.Client.Core.Models.Auth;
using VocabularyTrainer.Presentation.Resources;

namespace VocabularyTrainer.Presentation;

public sealed partial class AccountViewModel(IAccountClient account, IAccountSettingsClient settings, ActionRunner runner, IDialogs dialogs, INavigation navigation, IDataSource? source = null) : ObservableObject
{
	public ActionRunner Runner => runner;

	public bool CanWorkLocally => source is not null;

	/// <summary>Leaves the saved session as it is: coming back needs no password.</summary>
	public void WorkLocally() => source?.Open(local: true);

	[ObservableProperty]
	private string _displayName = account.CurrentUser?.DisplayName ?? "";

	[ObservableProperty]
	private string _currentPassword = "";

	[ObservableProperty]
	private string _newPassword = "";

	[ObservableProperty]
	private string _newPasswordAgain = "";

	[ObservableProperty]
	private string _linkEmail = "";

	[ObservableProperty]
	private string _linkCode = "";

	[ObservableProperty]
	private IReadOnlyList<UserIdentityDto> _identities = [];

	[ObservableProperty]
	private string _deletionPassword = "";

	[ObservableProperty]
	private string _deletionCode = "";

	public Task EnterAsync() => runner.RunAsync(async () =>
	{
		DisplayName = account.CurrentUser?.DisplayName ?? "";
		Identities = await settings.GetIdentitiesAsync();
	});

	public Task SaveNameAsync() => runner.RunAsync(async () =>
	{
		if (string.IsNullOrWhiteSpace(DisplayName))
			dialogs.ShowError(Strings.DisplayNameRequired);
		else if (Succeeded(await settings.UpdateDisplayNameAsync(DisplayName.Trim())))
			dialogs.ShowInfo(Strings.DisplayNameSaved);
	});

	public Task ChangePasswordAsync() => runner.RunAsync(async () =>
	{
		if (NewPassword.Length == 0)
			dialogs.ShowError(Strings.NewPasswordRequired);
		else if (NewPassword != NewPasswordAgain)
			dialogs.ShowError(Strings.PasswordsDoNotMatch);
		else if (Succeeded(await settings.ChangePasswordAsync(CurrentPassword, NewPassword)))
		{
			CurrentPassword = NewPassword = NewPasswordAgain = "";
			dialogs.ShowInfo(Strings.PasswordChanged);
		}
	});

	public Task SendLinkCodeAsync() => runner.RunAsync(async () =>
	{
		if (string.IsNullOrWhiteSpace(LinkEmail))
			dialogs.ShowError(Strings.EmailRequired);
		else if (Succeeded(await settings.SendLinkEmailCodeAsync(LinkEmail.Trim())))
			dialogs.ShowInfo(string.Format(Strings.CodeSent, LinkEmail.Trim()));
	});

	public Task LinkEmailAsync() => runner.RunAsync(async () =>
	{
		if (string.IsNullOrWhiteSpace(LinkEmail) || string.IsNullOrWhiteSpace(LinkCode))
			dialogs.ShowError(Strings.LinkEmailFieldsRequired);
		else if (Succeeded(await settings.LinkEmailAsync(LinkEmail.Trim(), LinkCode.Trim())))
		{
			LinkEmail = LinkCode = "";
			Identities = await settings.GetIdentitiesAsync();
			dialogs.ShowInfo(Strings.EmailLinked);
		}
	});

	public Task UnlinkAsync(UserIdentityDto identity) => runner.RunAsync(async () =>
	{
		if (!await dialogs.ConfirmAsync(Strings.ConfirmAction, Strings.UnlinkIdentityConfirmation, Strings.RemoveMethod))
			return;

		if (Succeeded(await settings.UnlinkIdentityAsync(identity.Id)))
			Identities = await settings.GetIdentitiesAsync();
	});

	public Task SignOutAsync() => runner.RunAsync(async () =>
	{
		await account.LogoutAsync();
		navigation.SignedOut();
	});

	public Task SignOutEverywhereAsync() => runner.RunAsync(async () =>
	{
		if (!await dialogs.ConfirmAsync(Strings.ConfirmAction, Strings.SignOutEverywhereConfirmation, Strings.SignOutEverywhere))
			return;

		await settings.SignOutEverywhereAsync();
		navigation.SignedOut();
	});

	public Task SendDeletionCodeAsync() => runner.RunAsync(async () =>
	{
		if (Succeeded(await settings.SendAccountDeletionCodeAsync()))
			dialogs.ShowInfo(Strings.DeletionCodeSent);
	});

	public Task DeleteAccountAsync() => runner.RunAsync(async () =>
	{
		if (DeletionPassword.Length == 0 && string.IsNullOrWhiteSpace(DeletionCode))
		{
			dialogs.ShowError(Strings.DeletionNeedsConfirmation);
			return;
		}

		if (!await dialogs.ConfirmAsync(Strings.DeleteAccount, Strings.DeleteAccountConfirmation, Strings.DeleteAccount))
			return;

		if (!Succeeded(await settings.DeleteAccountAsync(DeletionPassword, DeletionCode.Trim())))
			return;

		// A toast would go away with the session, so the sign-in screen says it.
		navigation.SignedOut(Strings.AccountDeleted);
	});

	private bool Succeeded(Result result)
	{
		if (!result.Successful)
			dialogs.ShowError(Messages.Of(result));
		return result.Successful;
	}
}

public enum SignInStep { SignIn, Register, Reset }

public sealed partial class SignInViewModel(IAccountClient account, Action signedIn, IDemoHint? demo = null, IDataSource? source = null) : ObservableObject
{
	public string? DemoHint => demo?.Text;

	/// <summary>The words can also be kept on this computer, without an account.</summary>
	public bool CanWorkLocally => source is not null;

	public void WorkLocally() => source?.Open(local: true);

	[ObservableProperty]
	private SignInStep _step;

	[ObservableProperty]
	private bool _isBusy;

	[ObservableProperty]
	private string _error = "";

	[ObservableProperty]
	private string _info = "";

	[ObservableProperty]
	private string _name = "";

	[ObservableProperty]
	private string _email = "";

	[ObservableProperty]
	private string _code = "";

	[ObservableProperty]
	private string _password = "";

	[ObservableProperty]
	private string _passwordAgain = "";

	/// <summary>The saved session could not be checked: it is still there and can be tried again.</summary>
	[ObservableProperty]
	private bool _canRestore;

	public void OfferRestore(string error)
	{
		CanRestore = true;
		Error = error;
	}

	public Task RestoreAsync() => RunAsync(async () =>
	{
		CanRestore = false;
		try
		{
			if (await account.TryRestoreSessionAsync())
				signedIn();
			else if (account.RestoreUnavailable)
				OfferRestore(Strings.ServerUnavailable);
			else
				Error = Strings.SessionExpired;
		}
		catch
		{
			CanRestore = true;
			throw;
		}
	});

	public void Open(SignInStep step)
	{
		Step = step;
		Error = Info = Code = Password = PasswordAgain = "";
	}

	/// <summary>The main button of the current step.</summary>
	public Task SubmitAsync() => Step switch
	{
		SignInStep.SignIn => RunAsync(async () =>
		{
			if (string.IsNullOrWhiteSpace(Email) || Password.Length == 0)
				Error = Strings.LoginAndPasswordRequired;
			else
				Complete(await account.LoginAsync(Email.Trim(), Password));
		}),
		SignInStep.Register => RunAsync(async () =>
		{
			if (AnyEmpty(Name, Email, Code, Password))
				Error = Strings.RegistrationFieldsRequired;
			else if (Password != PasswordAgain)
				Error = Strings.PasswordsDoNotMatch;
			else
				Complete(await account.RegisterAsync(Email.Trim(), Code.Trim(), Password, Name.Trim()));
		}),
		_ => RunAsync(async () =>
		{
			if (AnyEmpty(Email, Code, Password))
				Error = Strings.ResetFieldsRequired;
			else if (Password != PasswordAgain)
				Error = Strings.PasswordsDoNotMatch;
			else
			{
				var result = await account.ResetPasswordAsync(Email.Trim(), Code.Trim(), Password);
				if (!result.Successful)
				{
					Error = result.ErrorMessage;
					return;
				}

				Open(SignInStep.SignIn);
				Info = Strings.PasswordResetDone;
			}
		}),
	};

	public Task SendCodeAsync() => RunAsync(async () =>
	{
		if (string.IsNullOrWhiteSpace(Email))
		{
			Error = Strings.EmailRequired;
			return;
		}

		var result = Step == SignInStep.Register
			? await account.SendRegistrationCodeAsync(Email.Trim())
			: await account.SendPasswordResetCodeAsync(Email.Trim());
		if (result.Successful)
			Info = string.Format(Strings.CodeSent, Email.Trim());
		else
			Error = result.ErrorMessage;
	});

	private void Complete(Result result)
	{
		if (!result.Successful)
		{
			Error = result.ErrorMessage;
			return;
		}

		Password = PasswordAgain = Code = "";
		signedIn();
	}

	private async Task RunAsync(Func<Task> action)
	{
		if (IsBusy)
			return;

		IsBusy = true;
		Error = Info = "";
		try
		{
			await action();
		}
		catch (Exception ex) when (ServerFailures.IsTemporary(ex))
		{
			Error = Strings.ServerUnavailable;
		}
		catch (Exception ex)
		{
			Error = string.Format(Strings.UnexpectedError, ex.Message);
		}
		finally
		{
			IsBusy = false;
		}
	}

	private static bool AnyEmpty(params string[] values) => values.Any(string.IsNullOrWhiteSpace);
}
