using VocabularyTrainer.Client.Core.Services;
using VocabularyTrainer.ApiClient.Auth;
using VocabularyTrainer.WinForms.Features.Shell;
using VocabularyTrainer.WinForms.Shared;

namespace VocabularyTrainer.WinForms.Features.Account
{
	public class AccountPresenter
	{
		private readonly IAccountView _view;
		private readonly IShellView _shell;
		private readonly IAccountClient _accountClient;
		private readonly IAccountSettingsClient _accountSettingsClient;
		private readonly ViewActionRunner _runner;

		public AccountPresenter(
			IAccountView view,
			IShellView shell,
			IAccountClient accountClient,
			IAccountSettingsClient accountSettingsClient,
			ViewActionRunner runner)
		{
			_view = view;
			_shell = shell;
			_accountClient = accountClient;
			_accountSettingsClient = accountSettingsClient;
			_runner = runner;

			_view.LogoutRequested += OnLogoutRequested;
			_view.AccountPageEntered += OnAccountPageEntered;
			_view.SaveDisplayNameRequested += OnSaveDisplayNameRequested;
			_view.ChangePasswordRequested += OnChangePasswordRequested;
			_view.SendLinkEmailCodeRequested += OnSendLinkEmailCodeRequested;
			_view.LinkEmailRequested += OnLinkEmailRequested;
			_view.UnlinkIdentityRequested += OnUnlinkIdentityRequested;
			_view.SignOutEverywhereRequested += OnSignOutEverywhereRequested;
		}

		private async void OnLogoutRequested(object? sender, EventArgs e)
		{
			await _runner.RunAsync(async () =>
			{
				await _accountClient.LogoutAsync();
				_shell.RestartApplication();
			});
		}

		private async void OnAccountPageEntered(object? sender, EventArgs e)
		{
			await _runner.RunAsync(RefreshIdentitiesAsync);
		}

		private async void OnSaveDisplayNameRequested(object? sender, EventArgs e)
		{
			await _runner.RunAsync(async () =>
			{
				var displayName = _view.InputDisplayName;

				if (string.IsNullOrEmpty(displayName))
				{
					_shell.ShowError(Constants.DisplayNameRequired);
					return;
				}

				var result = await _accountSettingsClient.UpdateDisplayNameAsync(displayName);

				if (!result.Successful)
				{
					_shell.ShowError(result.ErrorMessage);
					return;
				}

				_shell.SetCurrentUser(_accountClient.CurrentUser);
				_shell.ShowInfo(Constants.DisplayNameSaved);
			});
		}

		private async void OnChangePasswordRequested(object? sender, EventArgs e)
		{
			await _runner.RunAsync(async () =>
			{
				if (string.IsNullOrEmpty(_view.InputNewPassword))
				{
					_shell.ShowError(Constants.NewPasswordRequired);
					return;
				}

				if (_view.InputNewPassword != _view.InputNewPasswordConfirmation)
				{
					_shell.ShowError(Constants.PasswordsDoNotMatch);
					return;
				}

				var result = await _accountSettingsClient.ChangePasswordAsync(_view.InputCurrentPassword, _view.InputNewPassword);

				if (!result.Successful)
				{
					_shell.ShowError(result.ErrorMessage);
					return;
				}

				_view.ClearPasswordInputs();
				_shell.ShowInfo(Constants.PasswordChanged);
			});
		}

		private async void OnSendLinkEmailCodeRequested(object? sender, EventArgs e)
		{
			await _runner.RunAsync(async () =>
			{
				var email = _view.InputLinkEmail;

				if (string.IsNullOrEmpty(email))
				{
					_shell.ShowError(Constants.EmailRequired);
					return;
				}

				var result = await _accountSettingsClient.SendLinkEmailCodeAsync(email);

				if (!result.Successful)
				{
					_shell.ShowError(result.ErrorMessage);
					return;
				}

				_shell.ShowInfo(string.Format(Constants.CodeSent, email));
			});
		}

		private async void OnLinkEmailRequested(object? sender, EventArgs e)
		{
			await _runner.RunAsync(async () =>
			{
				if (string.IsNullOrEmpty(_view.InputLinkEmail) || string.IsNullOrEmpty(_view.InputLinkCode))
				{
					_shell.ShowError(Constants.LinkEmailFieldsRequired);
					return;
				}

				var result = await _accountSettingsClient.LinkEmailAsync(_view.InputLinkEmail, _view.InputLinkCode);

				if (!result.Successful)
				{
					_shell.ShowError(result.ErrorMessage);
					return;
				}

				_view.ClearLinkEmailInputs();
				await RefreshIdentitiesAsync();
				_shell.ShowInfo(Constants.EmailLinked);
			});
		}

		private async void OnUnlinkIdentityRequested(object? sender, EventArgs e)
		{
			await _runner.RunAsync(async () =>
			{
				var identityId = _view.SelectedIdentityId;

				if (identityId is null)
				{
					_shell.ShowError(Constants.SelectSignInMethod);
					return;
				}

				if (!_shell.Confirm(Constants.UnlinkIdentityConfirmation)) return;

				var result = await _accountSettingsClient.UnlinkIdentityAsync(identityId.Value);

				if (!result.Successful)
				{
					_shell.ShowError(result.ErrorMessage);
					return;
				}

				await RefreshIdentitiesAsync();
			});
		}

		private async void OnSignOutEverywhereRequested(object? sender, EventArgs e)
		{
			await _runner.RunAsync(async () =>
			{
				if (!_shell.Confirm(Constants.SignOutEverywhereConfirmation)) return;

				await _accountSettingsClient.SignOutEverywhereAsync();
				_shell.RestartApplication();
			});
		}

		private async Task RefreshIdentitiesAsync()
		{
			var identities = await _accountSettingsClient.GetIdentitiesAsync();
			_view.LoadIdentities(identities);
		}
	}
}
