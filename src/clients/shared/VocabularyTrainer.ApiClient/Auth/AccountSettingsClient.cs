using System.Net.Http.Json;
using Common.Wrappers;
using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.Client.Core.Models.Auth;
using VocabularyTrainer.Client.Core.Services;
using CChangePasswordRequest = VocabularyTrainer.Api.Contract.Users.ChangePasswordRequest;
using CDeleteAccountRequest = VocabularyTrainer.Api.Contract.Users.DeleteAccountRequest;
using CLinkIdentityRequest = VocabularyTrainer.Api.Contract.Users.LinkIdentityRequest;
using CSendLinkCodeRequest = VocabularyTrainer.Api.Contract.Users.SendLinkCodeRequest;
using CUpdateProfileRequest = VocabularyTrainer.Api.Contract.Users.UpdateProfileRequest;
using CUserIdentityResponse = VocabularyTrainer.Api.Contract.Users.UserIdentityResponse;
using CUserResponse = VocabularyTrainer.Api.Contract.Users.UserResponse;

namespace VocabularyTrainer.ApiClient.Auth
{
	internal sealed class AccountSettingsClient(HttpClient httpClient, AccountClient accountClient)
		: IAccountSettingsClient
	{
		public async Task<List<UserIdentityDto>> GetIdentitiesAsync()
		{
			var identities = await httpClient.GetFromJsonAsync<List<CUserIdentityResponse>>("api/v1/me/identities") ?? [];
			return identities.Select(ClientMapping.ToIdentity).ToList();
		}

		public async Task<Result> UpdateDisplayNameAsync(string displayName)
		{
			using var response = await httpClient.PutAsJsonAsync("api/v1/me", new CUpdateProfileRequest(displayName));
			var failure = await ApiFailures.ToFailureAsync(response);

			if (failure is not null) return failure;

			var user = await response.Content.ReadFromJsonAsync<CUserResponse>();
			accountClient.UpdateCurrentUser(new UserModel(user!.Id, user.DisplayName));

			return Result.Success();
		}

		public async Task<Result> ChangePasswordAsync(string currentPassword, string newPassword)
		{
			var request = new CChangePasswordRequest(currentPassword, newPassword, null);
			using var response = await httpClient.PostAsJsonAsync("api/v1/me/password", request);

			return await ApiFailures.ToFailureAsync(response) ?? Result.Success();
		}

		public async Task<Result> SendLinkEmailCodeAsync(string email)
		{
			var request = new CSendLinkCodeRequest(IdentityProviders.Email, email);
			using var response = await httpClient.PostAsJsonAsync("api/v1/me/identities/codes", request);

			return await ApiFailures.ToFailureAsync(response) ?? Result.Success();
		}

		public async Task<Result> LinkEmailAsync(string email, string code)
		{
			var request = new CLinkIdentityRequest(IdentityProviders.Email, email, code);
			using var response = await httpClient.PostAsJsonAsync("api/v1/me/identities", request);

			return await ApiFailures.ToFailureAsync(response) ?? Result.Success();
		}

		public async Task<Result> UnlinkIdentityAsync(int identityId)
		{
			using var response = await httpClient.DeleteAsync($"api/v1/me/identities/{identityId}");

			return await ApiFailures.ToFailureAsync(response) ?? Result.Success();
		}

		public async Task<Result> SendAccountDeletionCodeAsync()
		{
			using var response = await httpClient.PostAsync("api/v1/me/deletion-code", content: null);

			return await ApiFailures.ToFailureAsync(response) ?? Result.Success();
		}

		public async Task<Result> DeleteAccountAsync(string password, string code)
		{
			using var request = new HttpRequestMessage(HttpMethod.Delete, "api/v1/me")
			{
				Content = JsonContent.Create(new CDeleteAccountRequest(password, code)),
			};
			using var response = await httpClient.SendAsync(request);
			var failure = await ApiFailures.ToFailureAsync(response);

			if (failure is not null) return failure;

			await accountClient.ForgetSessionAsync();

			return Result.Success();
		}

		public async Task SignOutEverywhereAsync()
		{
			using var response = await httpClient.PostAsync("api/v1/me/sessions/revoke", content: null);
			response.EnsureSuccessStatusCode();

			await accountClient.ForgetSessionAsync();
		}
	}
}
