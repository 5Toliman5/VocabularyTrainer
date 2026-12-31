using VocabularyTrainer.Client.Core.Services;
using System.Net;
using System.Net.Http.Json;
using Common.Wrappers;
using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.Client.Core.Models.Auth;
using CAuthTokensResponse = VocabularyTrainer.Api.Contract.Auth.AuthTokensResponse;
using CClientInfoDto = VocabularyTrainer.Api.Contract.Auth.ClientInfoDto;
using ExternalLoginRequest = VocabularyTrainer.Api.Contract.Auth.ExternalLoginRequest;
using CLoginRequest = VocabularyTrainer.Api.Contract.Auth.LoginRequest;
using CRefreshTokenRequest = VocabularyTrainer.Api.Contract.Auth.RefreshTokenRequest;
using CRegisterRequest = VocabularyTrainer.Api.Contract.Auth.RegisterRequest;
using CResetPasswordRequest = VocabularyTrainer.Api.Contract.Auth.ResetPasswordRequest;
using CSendCodeRequest = VocabularyTrainer.Api.Contract.Auth.SendCodeRequest;
using CVerificationPurpose = VocabularyTrainer.Api.Contract.Auth.VerificationPurpose;

namespace VocabularyTrainer.ApiClient.Auth
{
	// Owns the session: talks to api/auth over a plain HttpClient (no AuthHeaderHandler, to avoid recursion)
	// and hands access tokens to AuthHeaderHandler for all other calls.
	internal sealed class AccountClient(
		HttpClient authHttpClient,
		ITokenStore tokenStore,
		CClientInfoDto client) : IAccountClient, IAccessTokenProvider
	{
		// Renew slightly before expiry so a token does not die in flight.
		private static readonly TimeSpan ExpiryMargin = TimeSpan.FromSeconds(30);

		private readonly SemaphoreSlim _refreshLock = new(1, 1);
		private string? _accessToken;
		private DateTime _accessTokenExpiresAt;
		private string? _refreshToken;

		private bool _persisted;

		public bool RestoreUnavailable { get; private set; }

		public UserModel? CurrentUser { get; private set; }

		public async Task<bool> TryRestoreSessionAsync()
		{
			RestoreUnavailable = false;

			try
			{
				return await RefreshAccessTokenAsync(null, CancellationToken.None) is not null;
			}
			catch (Exception ex) when (ApiFailures.IsHttpFailure(ex) || ex is TimeoutException)
			{
				RestoreUnavailable = true;
				return false;
			}
		}

		public Task<Result> LoginAsync(string login, string password)
		{
			return AuthenticateAsync("api/v1/auth/login", new CLoginRequest(login, password, client));
		}

		public Task<Result> LoginExternalAsync(string provider, string credential, string? displayNameHint = null)
		{
			var request = new ExternalLoginRequest(credential, displayNameHint, client);
			var url = $"api/v1/auth/external/{Uri.EscapeDataString(provider)}";

			return AuthenticateAsync(url, request);
		}

		public Task<Result> SendRegistrationCodeAsync(string email) => SendCodeAsync(email, CVerificationPurpose.Register);

		public Task<Result> RegisterAsync(string email, string code, string password, string displayName)
		{
			var request = new CRegisterRequest(IdentityProviders.Email, email, code, password, displayName, client);
			return AuthenticateAsync("api/v1/auth/register", request);
		}

		public Task<Result> SendPasswordResetCodeAsync(string email) => SendCodeAsync(email, CVerificationPurpose.ResetPassword);

		public async Task<Result> ResetPasswordAsync(string email, string code, string newPassword)
		{
			var request = new CResetPasswordRequest(IdentityProviders.Email, email, code, newPassword);
			using var response = await authHttpClient.PostAsJsonAsync("api/v1/auth/password/reset", request);

			return await ApiFailures.ToFailureAsync(response) ?? Result.Success();
		}

		public async Task LogoutAsync()
		{
			var refreshToken = await ForgetSessionAsync();

			if (refreshToken is null) return;

			try
			{
				using var response = await authHttpClient.PostAsJsonAsync("api/v1/auth/logout", new CRefreshTokenRequest(refreshToken));
			}
			catch (Exception ex) when (ApiFailures.IsHttpFailure(ex))
			{
				// Best effort: the local session is already gone; the server token simply expires.
			}
		}

		public async Task<string?> GetAccessTokenAsync(CancellationToken cancellationToken)
		{
			if (IsAccessTokenFresh()) return _accessToken;

			if (_refreshToken is null) return null;

			return await RefreshAccessTokenAsync(_accessToken, cancellationToken);
		}

		public async Task<string?> RefreshAccessTokenAsync(string? rejectedToken, CancellationToken cancellationToken)
		{
			await _refreshLock.WaitAsync(cancellationToken);

			try
			{
				// Several requests can fail at once; the first one refreshes, the rest reuse its result.
				if (_accessToken is not null && _accessToken != rejectedToken && DateTime.UtcNow < _accessTokenExpiresAt)
				{
					return _accessToken;
				}

				using var lease = await tokenStore.AcquireAsync(cancellationToken);
				var stored = tokenStore.Load();

				int? expectedUser = null;

				if (rejectedToken is null)
				{
					_refreshToken = stored;
					_persisted = !string.IsNullOrEmpty(stored);
				}
				else if (_persisted && stored != _refreshToken)
				{
					// Another process rotated the token, signed out or signed into a different account.
					if (string.IsNullOrEmpty(stored))
					{
						ResetMemory();
						return null;
					}

					expectedUser = CurrentUser?.Id;
					_refreshToken = stored;
				}

				if (string.IsNullOrEmpty(_refreshToken)) return null;

				var request = new CRefreshTokenRequest(_refreshToken);
				using var response = await authHttpClient.PostAsJsonAsync("api/v1/auth/refresh", request, cancellationToken);

				if (response.StatusCode == HttpStatusCode.Unauthorized)
				{
					ClearSession();
					return null;
				}

				response.EnsureSuccessStatusCode();

				var tokens = await response.Content.ReadFromJsonAsync<CAuthTokensResponse>(cancellationToken);

				// Never replay a request as another user. Their session stays saved for them.
				if (expectedUser is { } id && tokens!.User.Id != id)
				{
					tokenStore.Save(tokens.RefreshToken);
					ResetMemory();
					return null;
				}

				ApplyTokens(tokens!);

				return _accessToken;
			}
			finally
			{
				_refreshLock.Release();
			}
		}

		internal void UpdateCurrentUser(UserModel user) => CurrentUser = user;

		Task IAccessTokenProvider.InvalidateAsync(string rejectedToken) => ForgetSessionAsync(rejectedToken);

		internal async Task<string?> ForgetSessionAsync(string? rejectedToken = null)
		{
			await _refreshLock.WaitAsync();

			try
			{
				if (rejectedToken is not null && _accessToken != rejectedToken) return null;

				using var lease = await tokenStore.AcquireAsync(CancellationToken.None);
				var refresh = _refreshToken;

				ClearSession();
				return refresh;
			}
			finally
			{
				_refreshLock.Release();
			}
		}

		private async Task<Result> SendCodeAsync(string email, CVerificationPurpose purpose)
		{
			var request = new CSendCodeRequest(IdentityProviders.Email, email, purpose);
			using var response = await authHttpClient.PostAsJsonAsync("api/v1/auth/codes", request);

			return await ApiFailures.ToFailureAsync(response) ?? Result.Success();
		}

		private async Task<Result> AuthenticateAsync<TRequest>(string url, TRequest request)
		{
			using var response = await authHttpClient.PostAsJsonAsync(url, request);
			var failure = await ApiFailures.ToFailureAsync(response);

			if (failure is not null) return failure;

			var tokens = await response.Content.ReadFromJsonAsync<CAuthTokensResponse>();

			using var lease = await tokenStore.AcquireAsync(CancellationToken.None);
			ApplyTokens(tokens!);

			return Result.Success();
		}

		private bool IsAccessTokenFresh()
		{
			return _accessToken is not null && DateTime.UtcNow < _accessTokenExpiresAt - ExpiryMargin;
		}

		private void ApplyTokens(CAuthTokensResponse tokens)
		{
			_accessToken = tokens.AccessToken;
			_accessTokenExpiresAt = tokens.AccessTokenExpiresAt.ToUniversalTime();
			_refreshToken = tokens.RefreshToken;
			CurrentUser = new UserModel(tokens.User.Id, tokens.User.DisplayName);

			tokenStore.Save(tokens.RefreshToken);
			_persisted = tokenStore.Load() == _refreshToken;
		}

		private void ClearSession()
		{
			if (_persisted && tokenStore.Load() == _refreshToken) tokenStore.Clear();

			ResetMemory();
		}

		private void ResetMemory()
		{
			_accessToken = null;
			_refreshToken = null;
			_persisted = false;
			CurrentUser = null;
		}
	}
}
