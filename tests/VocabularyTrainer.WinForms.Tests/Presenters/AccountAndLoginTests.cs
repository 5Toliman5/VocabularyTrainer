using VocabularyTrainer.Client.Core.Services;
using System.Reflection;
using Common.Wrappers;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute.ExceptionExtensions;
using VocabularyTrainer.ApiClient.Auth;
using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.Client.Core.Models.Auth;
using VocabularyTrainer.WinForms.Features.Account;
using VocabularyTrainer.WinForms.Features.Login;
using VocabularyTrainer.WinForms.Shared;
using VocabularyTrainer.WinForms.Tests.Support;

namespace VocabularyTrainer.WinForms.Tests.PresenterTests
{
	public class AccountPresenterTests
	{
		private readonly PresenterContext _context = new();
		private readonly IAccountView _view = Substitute.For<IAccountView>();
		private readonly IAccountClient _account = Substitute.For<IAccountClient>();
		private readonly IAccountSettingsClient _settings = Substitute.For<IAccountSettingsClient>();

		public AccountPresenterTests()
		{
			_view.InputDisplayName.Returns("Name");
			_view.InputCurrentPassword.Returns("old");
			_view.InputNewPassword.Returns("new");
			_view.InputNewPasswordConfirmation.Returns("new");
			_view.InputLinkEmail.Returns("a@b.c");
			_view.InputLinkCode.Returns("123456");
			_view.SelectedIdentityId.Returns(3);
			_settings.GetIdentitiesAsync().Returns([new UserIdentityDto(3, "email", "a@b.c", default, null)]);
			_settings.UpdateDisplayNameAsync("Name").Returns(Result.Success());
			_settings.ChangePasswordAsync("old", "new").Returns(Result.Success());
			_settings.SendLinkEmailCodeAsync("a@b.c").Returns(Result.Success());
			_settings.LinkEmailAsync("a@b.c", "123456").Returns(Result.Success());
			_settings.UnlinkIdentityAsync(3).Returns(Result.Success());
			_ = new AccountPresenter(_view, _context.Shell, _account, _settings, _context.Runner);
		}

		[Fact]
		public void Entering_LoadsTheIdentities()
		{
			_view.AccountPageEntered += Raise.Event();

			_view.Received().LoadIdentities(Arg.Is<IReadOnlyList<UserIdentityDto>>(list => list.Count == 1));
		}

		[Fact]
		public void Logout_RestartsTheApplication()
		{
			_view.LogoutRequested += Raise.Event();

			_account.Received().LogoutAsync();
			_context.Shell.Received().RestartApplication();
		}

		[Fact]
		public void SavingTheName_UpdatesTheWindow()
		{
			_account.CurrentUser.Returns(new UserModel(1, "Name"));

			_view.SaveDisplayNameRequested += Raise.Event();

			_context.Shell.Received().SetCurrentUser(new UserModel(1, "Name"));
			_context.Shell.Received().ShowInfo(Constants.DisplayNameSaved);
		}

		[Fact]
		public void ChangingThePassword_ClearsTheInputs()
		{
			_view.ChangePasswordRequested += Raise.Event();

			_view.Received().ClearPasswordInputs();
			_context.Shell.Received().ShowInfo(Constants.PasswordChanged);
		}

		[Fact]
		public void Linking_SendsTheCodeThenLinks()
		{
			_view.SendLinkEmailCodeRequested += Raise.Event();
			_view.LinkEmailRequested += Raise.Event();

			_context.Shell.Received().ShowInfo(string.Format(Constants.CodeSent, "a@b.c"));
			_view.Received().ClearLinkEmailInputs();
			_view.Received().LoadIdentities(Arg.Any<IReadOnlyList<UserIdentityDto>>());
			_context.Shell.Received().ShowInfo(Constants.EmailLinked);
		}

		[Theory]
		[InlineData(false, 0)]
		[InlineData(true, 1)]
		public async Task Unlinking_AndSigningOut_NeedConfirmation(bool confirmed, int calls)
		{
			_context.Shell.Confirm(Arg.Any<string>()).Returns(confirmed);

			_view.UnlinkIdentityRequested += Raise.Event();
			_view.SignOutEverywhereRequested += Raise.Event();

			await _settings.Received(calls).UnlinkIdentityAsync(3);
			await _settings.Received(calls).SignOutEverywhereAsync();
			_context.Shell.Received(calls).RestartApplication();
		}

		[Fact]
		public void ServerFailures_AreShown()
		{
			_settings.UpdateDisplayNameAsync("Name").Returns(Result.Failure("name"));
			_settings.ChangePasswordAsync("old", "new").Returns(Result.Failure("password"));
			_settings.SendLinkEmailCodeAsync("a@b.c").Returns(Result.Failure("code"));
			_settings.LinkEmailAsync("a@b.c", "123456").Returns(Result.Failure("link"));
			_settings.UnlinkIdentityAsync(3).Returns(Result.Failure("unlink"));
			_context.Shell.Confirm(Arg.Any<string>()).Returns(true);

			_view.SaveDisplayNameRequested += Raise.Event();
			_view.ChangePasswordRequested += Raise.Event();
			_view.SendLinkEmailCodeRequested += Raise.Event();
			_view.LinkEmailRequested += Raise.Event();
			_view.UnlinkIdentityRequested += Raise.Event();

			foreach (var message in new[] { "name", "password", "code", "link", "unlink" })
			{
				_context.Shell.Received().ShowError(message);
			}
		}

		[Fact]
		public void EmptyInputs_AreRejected()
		{
			_view.InputDisplayName.Returns("");
			_view.InputNewPassword.Returns("");
			_view.InputLinkEmail.Returns("");
			_view.SelectedIdentityId.Returns((int?)null);

			_view.SaveDisplayNameRequested += Raise.Event();
			_view.ChangePasswordRequested += Raise.Event();
			_view.SendLinkEmailCodeRequested += Raise.Event();
			_view.LinkEmailRequested += Raise.Event();
			_view.UnlinkIdentityRequested += Raise.Event();

			_context.Shell.Received().ShowError(Constants.DisplayNameRequired);
			_context.Shell.Received().ShowError(Constants.NewPasswordRequired);
			_context.Shell.Received().ShowError(Constants.EmailRequired);
			_context.Shell.Received().ShowError(Constants.LinkEmailFieldsRequired);
			_context.Shell.Received().ShowError(Constants.SelectSignInMethod);
			Assert.Empty(_settings.ReceivedCalls());
		}

		[Fact]
		public void MismatchedPasswords_AreRejected()
		{
			_view.InputNewPasswordConfirmation.Returns("other");

			_view.ChangePasswordRequested += Raise.Event();

			_context.Shell.Received().ShowError(Constants.PasswordsDoNotMatch);
		}
	}

	// ShowModal opens the real dialog, so the handlers are invoked directly against a substitute view.
	public class LoginFormPresenterTests
	{
		private readonly IAccountClient _account = Substitute.For<IAccountClient>();
		private readonly ILoginFormView _view = Substitute.For<ILoginFormView>();
		private readonly LoginFormPresenter _presenter;

		public LoginFormPresenterTests()
		{
			_presenter = new LoginFormPresenter(_account, NullLogger<LoginFormPresenter>.Instance);
			typeof(LoginFormPresenter).GetField("_view", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(_presenter, _view);

			_view.SignInLogin.Returns("a@b.c");
			_view.SignInPassword.Returns("secret");
			_view.RegisterName.Returns("Name");
			_view.RegisterEmail.Returns("a@b.c");
			_view.RegisterCode.Returns("123456");
			_view.RegisterPassword.Returns("secret");
			_view.RegisterPasswordConfirmation.Returns("secret");
			_view.ResetEmail.Returns("a@b.c");
			_view.ResetCode.Returns("123456");
			_view.ResetNewPassword.Returns("secret");
			_view.ResetConfirmation.Returns("secret");
			_account.LoginAsync("a@b.c", "secret").Returns(Result.Success());
			_account.RegisterAsync("a@b.c", "123456", "secret", "Name").Returns(Result.Success());
			_account.SendRegistrationCodeAsync("a@b.c").Returns(Result.Success());
			_account.SendPasswordResetCodeAsync("a@b.c").Returns(Result.Success());
			_account.ResetPasswordAsync("a@b.c", "123456", "secret").Returns(Result.Success());
		}

		[Theory]
		[InlineData("OnSignInRequested")]
		[InlineData("OnRegisterRequested")]
		public void Success_ClosesTheDialog(string handler)
		{
			Invoke(handler);

			_view.Received().CompleteSuccessfully();
			_view.Received().SetBusy(false);
		}

		[Theory]
		[InlineData("OnSendRegistrationCodeRequested")]
		[InlineData("OnSendResetCodeRequested")]
		public void SendingACode_IsAnnounced(string handler)
		{
			Invoke(handler);

			_view.Received().ShowInfo(string.Format(Constants.CodeSent, "a@b.c"));
		}

		[Fact]
		public void ResettingThePassword_ReturnsToSignIn()
		{
			Invoke("OnResetPasswordRequested");

			_view.Received().ShowSignInPage("a@b.c");
			_view.Received().ShowInfo(Constants.PasswordResetDone);
		}

		[Fact]
		public void ServerFailures_AreShownAndKeepTheDialogOpen()
		{
			_account.LoginAsync("a@b.c", "secret").Returns(Result.Failure("login"));
			_account.SendRegistrationCodeAsync("a@b.c").Returns(Result.Failure("code"));
			_account.ResetPasswordAsync("a@b.c", "123456", "secret").Returns(Result.Failure("reset"));

			Invoke("OnSignInRequested");
			Invoke("OnSendRegistrationCodeRequested");
			Invoke("OnResetPasswordRequested");

			_view.Received().ShowError("login");
			_view.Received().ShowError("code");
			_view.Received().ShowError("reset");
			_view.DidNotReceive().CompleteSuccessfully();
		}

		[Fact]
		public void EmptyFields_AreRejected()
		{
			_view.SignInLogin.Returns("");
			_view.RegisterName.Returns("");
			_view.RegisterEmail.Returns("");
			_view.ResetEmail.Returns("");

			Invoke("OnSignInRequested");
			Invoke("OnRegisterRequested");
			Invoke("OnSendRegistrationCodeRequested");
			Invoke("OnResetPasswordRequested");

			_view.Received().ShowError(Constants.LoginAndPasswordRequired);
			_view.Received().ShowError(Constants.RegistrationFieldsRequired);
			_view.Received().ShowError(Constants.EmailRequired);
			_view.Received().ShowError(Constants.ResetFieldsRequired);
			Assert.Empty(_account.ReceivedCalls());
		}

		[Fact]
		public void MismatchedPasswords_AreRejected()
		{
			_view.RegisterPasswordConfirmation.Returns("other");
			_view.ResetConfirmation.Returns("other");

			Invoke("OnRegisterRequested");
			Invoke("OnResetPasswordRequested");

			_view.Received(2).ShowError(Constants.PasswordsDoNotMatch);
		}

		[Fact]
		public void Exceptions_AreTurnedIntoMessages()
		{
			_account.LoginAsync("a@b.c", "secret").ThrowsAsync(PresenterContext.Unreachable());
			Invoke("OnSignInRequested");
			_view.Received().ShowError(Constants.ServerUnavailable);

			_account.LoginAsync("a@b.c", "secret").ThrowsAsync(new InvalidOperationException("boom"));
			Invoke("OnSignInRequested");
			_view.Received().ShowError(string.Format(Constants.UnexpectedError, "boom"));
		}

		private void Invoke(string handler) =>
			typeof(LoginFormPresenter).GetMethod(handler, BindingFlags.NonPublic | BindingFlags.Instance)
				.Invoke(_presenter, [_view, EventArgs.Empty]);
	}
}
