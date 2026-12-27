using VocabularyTrainer.Client.Core.Models.Auth;

namespace VocabularyTrainer.WinForms.Features.Account
{
	public interface IAccountView
	{
		event EventHandler? AccountPageEntered;
		event EventHandler? SaveDisplayNameRequested;
		event EventHandler? ChangePasswordRequested;
		event EventHandler? SendLinkEmailCodeRequested;
		event EventHandler? LinkEmailRequested;
		event EventHandler? UnlinkIdentityRequested;
		event EventHandler? SignOutEverywhereRequested;
		event EventHandler? LogoutRequested;

		string InputDisplayName { get; }
		string InputCurrentPassword { get; }
		string InputNewPassword { get; }
		string InputNewPasswordConfirmation { get; }
		string InputLinkEmail { get; }
		string InputLinkCode { get; }
		int? SelectedIdentityId { get; }

		void LoadIdentities(IReadOnlyList<UserIdentityDto> identities);
		void ClearPasswordInputs();
		void ClearLinkEmailInputs();
	}
}
