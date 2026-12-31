using System.Net;
using global::Common.Wrappers;
using Microsoft.Extensions.DependencyInjection;
using VocabularyTrainer.Api.Contract.Auth;
using VocabularyTrainer.Api.Contract.Users;
using VocabularyTrainer.ApiClient;
using VocabularyTrainer.ApiClient.Auth;
using VocabularyTrainer.Client.Core.Services;
using VocabularyTrainer.UnitTests.Support;

namespace VocabularyTrainer.UnitTests.ApiClientTests;

internal sealed class MemoryTokenStore : ITokenStore
{
	public string? Value { get; set; }
	public bool Broken { get; set; }

	public string? Load() => Broken ? null : Value;

	public void Save(string refreshToken)
	{
		if (!Broken) Value = refreshToken;
	}

	public void Clear() => Value = null;
}

public class AccountClientTests
{
	private readonly FakeHttp _http = new();
	private readonly MemoryTokenStore _store = new();
	private readonly AccountClient _client;

	public AccountClientTests() => _client = new AccountClient(_http.Client(), _store, new ClientInfoDto("Tests", "pc"));

	private static AuthTokensResponse Tokens(string access, string refresh, int minutes = 15) =>
		new(access, DateTime.UtcNow.AddMinutes(minutes), refresh, DateTime.UtcNow.AddDays(1), new UserResponse(1, "Ann"));

	private async Task SignInAsync(int minutes = 15)
	{
		_http.Reply(json: Tokens("a1", "r1", minutes));
		Assert.True((await _client.LoginAsync("a@b.com", "pw")).Successful);
	}

	[Fact]
	public async Task Login_KeepsTheSession()
	{
		await SignInAsync();

		Assert.Equal("Ann", _client.CurrentUser!.DisplayName);
		Assert.Equal("r1", _store.Value);
		Assert.Equal("a1", await _client.GetAccessTokenAsync(default));
		Assert.Single(_http.Requests);
		Assert.Contains("\"clientType\":\"Tests\"", _http.Requests[0].Body);
	}

	[Fact]
	public async Task Login_ReportsFailure()
	{
		_http.Reply(HttpStatusCode.Unauthorized, new { detail = "no" });

		var result = await _client.LoginAsync("a@b.com", "pw");

		Assert.Equal((ResultErrorKind.Unauthorized, "no"), (result.ErrorKind, result.ErrorMessage));
		Assert.Null(_client.CurrentUser);
		Assert.Null(await _client.GetAccessTokenAsync(default));
	}

	[Fact]
	public async Task RegisterAndExternalLogin_UseTheirEndpoints()
	{
		_http.Reply(json: Tokens("a1", "r1")).Reply(json: Tokens("a2", "r2"));

		await _client.RegisterAsync("a@b.com", "1", "pw", "Ann");
		await _client.LoginExternalAsync("g oogle", "cred", "hint");

		Assert.Equal("/api/v1/auth/register", _http.Requests[0].PathAndQuery);
		Assert.Equal("/api/v1/auth/external/g%20oogle", _http.Requests[1].PathAndQuery);
		Assert.Equal("r2", _store.Value);
	}

	[Fact]
	public async Task Restore_RotatesTheStoredToken()
	{
		_store.Value = "r0";
		_http.Reply(json: Tokens("a1", "r1"));

		Assert.True(await _client.TryRestoreSessionAsync());
		Assert.False(_client.RestoreUnavailable);
		Assert.Equal("r1", _store.Value);
		Assert.Contains("r0", _http.Requests[0].Body);
	}

	[Fact]
	public async Task Restore_WithoutATokenDoesNotCallTheServer()
	{
		Assert.False(await _client.TryRestoreSessionAsync());
		Assert.Empty(_http.Requests);
	}

	[Fact]
	public async Task Restore_ClearsARejectedToken()
	{
		_store.Value = "r0";
		_http.Reply(HttpStatusCode.Unauthorized);

		Assert.False(await _client.TryRestoreSessionAsync());
		Assert.False(_client.RestoreUnavailable);
		Assert.Null(_store.Value);
	}

	public static TheoryData<Exception> Outages => new() { new HttpRequestException("down"), new TaskCanceledException(), new TimeoutException() };

	[Theory]
	[MemberData(nameof(Outages))]
	public async Task Restore_KeepsTheTokenWhileTheServerIsUnavailable(Exception outage)
	{
		_store.Value = "r0";
		_http.Throw(outage);

		Assert.False(await _client.TryRestoreSessionAsync());
		Assert.True(_client.RestoreUnavailable);
		Assert.Equal("r0", _store.Value);
	}

	[Fact]
	public async Task ExpiringToken_IsRefreshedOnce()
	{
		await SignInAsync(minutes: 0);
		_http.Reply(json: Tokens("a2", "r2"));

		var tokens = await Task.WhenAll(_client.GetAccessTokenAsync(default), _client.GetAccessTokenAsync(default));

		Assert.Equal(["a2", "a2"], tokens!);
		Assert.Equal(2, _http.Requests.Count);
	}

	[Fact]
	public async Task RejectedToken_IsReplacedOnce()
	{
		await SignInAsync();
		_http.Reply(json: Tokens("a2", "r2"));

		Assert.Equal("a2", await _client.RefreshAccessTokenAsync("a1", default));
		Assert.Equal("a2", await _client.RefreshAccessTokenAsync("a1", default));
		Assert.Equal(2, _http.Requests.Count);
	}

	[Fact]
	public async Task Refresh_NeverContinuesAsAnotherAccount()
	{
		await SignInAsync();
		_store.Value = "someone-else";
		_http.Reply(json: Tokens("b1", "s2") with { User = new UserResponse(2, "Bob") });

		Assert.Null(await _client.RefreshAccessTokenAsync("a1", default));
		Assert.Null(_client.CurrentUser);
		Assert.Equal("s2", _store.Value);
	}

	[Fact]
	public async Task Refresh_ContinuesWithTheTokenAnotherProcessRotated()
	{
		await SignInAsync();
		_store.Value = "r2";
		_http.Reply(json: Tokens("a3", "r3"));

		Assert.Equal("a3", await _client.RefreshAccessTokenAsync("a1", default));
		Assert.Contains("r2", _http.Requests[1].Body);
		Assert.Equal("r3", _store.Value);
	}

	[Fact]
	public async Task Refresh_StopsWhenAnotherProcessSignedOut()
	{
		await SignInAsync();
		_store.Value = null;

		Assert.Null(await _client.RefreshAccessTokenAsync("a1", default));
		Assert.Single(_http.Requests);
	}

	[Fact]
	public async Task Refresh_WorksWhenTheTokenCannotBePersisted()
	{
		_store.Broken = true;
		await SignInAsync();
		_http.Reply(json: Tokens("a2", "r2"));

		Assert.Equal("a2", await _client.RefreshAccessTokenAsync("a1", default));
	}

	[Fact]
	public async Task Refresh_SurfacesServerErrors()
	{
		await SignInAsync();
		_http.Reply(HttpStatusCode.InternalServerError);

		await Assert.ThrowsAsync<HttpRequestException>(() => _client.RefreshAccessTokenAsync("a1", default));
		Assert.Equal("r1", _store.Value);
	}

	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public async Task Logout_ForgetsLocallyEvenWhenTheServerIsDown(bool online)
	{
		await SignInAsync();
		if (online) _http.Reply(HttpStatusCode.NoContent);
		else _http.Throw(new HttpRequestException("down"));

		await _client.LogoutAsync();

		Assert.Null(_store.Value);
		Assert.Null(_client.CurrentUser);
		Assert.Equal("/api/v1/auth/logout", _http.Requests[1].PathAndQuery);
	}

	[Fact]
	public async Task Logout_WithoutASessionIsSilent()
	{
		await _client.LogoutAsync();

		Assert.Empty(_http.Requests);
	}

	[Fact]
	public async Task Invalidate_IgnoresAStaleRejection()
	{
		await SignInAsync();

		await ((IAccessTokenProvider)_client).InvalidateAsync("old");
		Assert.Equal("r1", _store.Value);

		await ((IAccessTokenProvider)_client).InvalidateAsync("a1");
		Assert.Null(_store.Value);
	}

	[Fact]
	public async Task Codes_AndPasswordReset()
	{
		_http.Reply(HttpStatusCode.Accepted).Reply(HttpStatusCode.Accepted)
			.Reply(HttpStatusCode.NoContent).Reply(HttpStatusCode.TooManyRequests);

		Assert.True((await _client.SendRegistrationCodeAsync("a@b.com")).Successful);
		Assert.True((await _client.SendPasswordResetCodeAsync("a@b.com")).Successful);
		Assert.True((await _client.ResetPasswordAsync("a@b.com", "1", "pw")).Successful);
		Assert.Equal(ResultErrorKind.TooManyRequests, (await _client.SendRegistrationCodeAsync("a@b.com")).ErrorKind);
		Assert.Contains("Register", _http.Requests[0].Body);
		Assert.Contains("ResetPassword", _http.Requests[1].Body);
	}

	[Fact]
	public async Task Settings()
	{
		await SignInAsync();
		var settings = new AccountSettingsClient(_http.Client(), _client);
		_http.Reply(json: new[] { new UserIdentityResponse(1, "email", "a@b.com", DateTime.UtcNow, null) })
			.ReplyRaw(HttpStatusCode.OK, "null")
			.Reply(json: new UserResponse(1, "Bob"))
			.Reply(HttpStatusCode.BadRequest)
			.Reply(HttpStatusCode.NoContent)
			.Reply(HttpStatusCode.Accepted)
			.Reply()
			.Reply(HttpStatusCode.NoContent)
			.Reply(HttpStatusCode.NoContent);

		Assert.Equal("a@b.com", Assert.Single(await settings.GetIdentitiesAsync()).ProviderKey);
		Assert.Empty(await settings.GetIdentitiesAsync());
		Assert.True((await settings.UpdateDisplayNameAsync("Bob")).Successful);
		Assert.Equal("Bob", _client.CurrentUser!.DisplayName);
		Assert.False((await settings.UpdateDisplayNameAsync("")).Successful);
		Assert.True((await settings.ChangePasswordAsync("a", "b")).Successful);
		Assert.True((await settings.SendLinkEmailCodeAsync("c@d.com")).Successful);
		Assert.True((await settings.LinkEmailAsync("c@d.com", "1")).Successful);
		Assert.True((await settings.UnlinkIdentityAsync(2)).Successful);
		await settings.SignOutEverywhereAsync();

		Assert.Null(_store.Value);
		Assert.Null(_client.CurrentUser);
	}
}

public class ApiClientRegistrationTests
{
	[Fact]
	public void EveryScopeGetsItsOwnSession()
	{
		var services = new ServiceCollection();
		services.AddScoped<ITokenStore, MemoryTokenStore>();
		services.AddApiClient("http://localhost:1/", "Tests");
		using var provider = services.BuildServiceProvider(validateScopes: true);
		using var first = provider.CreateScope();
		using var second = provider.CreateScope();

		Type[] types =
		[
			typeof(IAccountClient), typeof(IAccountSettingsClient), typeof(IWordsClient), typeof(IDictionariesClient),
			typeof(ITrainingClient), typeof(IAlgorithmCatalog), typeof(IWordTrainerService),
		];

		Assert.All(types, type => Assert.NotNull(first.ServiceProvider.GetRequiredService(type)));
		Assert.NotSame(
			first.ServiceProvider.GetRequiredService<HttpClient>(),
			second.ServiceProvider.GetRequiredService<HttpClient>());
	}

	[Fact]
	public async Task RegisteredClients_ReportAnUnreachableServer()
	{
		var services = new ServiceCollection();
		services.AddScoped<ITokenStore>(_ => new MemoryTokenStore { Value = "r" });
		services.AddApiClient("http://127.0.0.1:1/", "Tests");
		using var provider = services.BuildServiceProvider();
		using var scope = provider.CreateScope();
		var account = scope.ServiceProvider.GetRequiredService<IAccountClient>();

		Assert.False(await account.TryRestoreSessionAsync());
		Assert.True(account.RestoreUnavailable);
	}
}
