using Common.Wrappers;
using VocabularyTrainer.Client.Core.Models.Auth;

namespace VocabularyTrainer.ApiClient.Auth
{
	// Settings of the signed-in account (api/me). Calls go through the authenticated HttpClient.
	public interface IAccountSettingsClient
	{
		Task<List<UserIdentityDto>> GetIdentitiesAsync();

		Task<Result> UpdateDisplayNameAsync(string displayName);

		// Keeps this device signed in and signs out every other one.
		Task<Result> ChangePasswordAsync(string currentPassword, string newPassword);

		Task<Result> SendLinkEmailCodeAsync(string email);

		Task<Result> LinkEmailAsync(string email, string code);

		Task<Result> UnlinkIdentityAsync(int identityId);

		// Signs out every device, this one included.
		Task SignOutEverywhereAsync();

		Task<Result> SendAccountDeletionCodeAsync();

		// Deletes the account on the server and forgets the session here. Either argument confirms it.
		Task<Result> DeleteAccountAsync(string password, string code);
	}
}
