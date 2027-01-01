using System.Security.Cryptography;
using System.Text;
using global::Common.Wrappers;
using Microsoft.Extensions.Options;
using NSubstitute.ExceptionExtensions;
using VocabularyTrainer.Application.Services.Auth;
using VocabularyTrainer.Domain.Exceptions;
using VocabularyTrainer.Domain.Models;
using VocabularyTrainer.Domain.Models.Auth;
using VocabularyTrainer.Domain.Repositories;
using VocabularyTrainer.Domain.Services;

namespace VocabularyTrainer.UnitTests.AuthTests;

public class AuthServiceTests
{
	private const string Email = "a@b.com";
	private const string Password = "password-1";

	private readonly IUserRepository _users = Substitute.For<IUserRepository>();
	private readonly IUserIdentityRepository _identities = Substitute.For<IUserIdentityRepository>();
	private readonly IRefreshTokenRepository _tokens = Substitute.For<IRefreshTokenRepository>();
	private readonly IVerificationCodeService _codes = Substitute.For<IVerificationCodeService>();
	private readonly IExternalAuthProviderRegistry _providers = Substitute.For<IExternalAuthProviderRegistry>();
	private readonly IPasswordHasher _hasher = Substitute.For<IPasswordHasher>();
	private readonly ITokenService _tokenService = Substitute.For<ITokenService>();
	private readonly AuthOptions _options = new();
	private readonly AuthService _service;
	private static readonly ClientInfo Client = new("Tests", "pc");

	public AuthServiceTests()
	{
		_tokenService.CreateAccessToken(Arg.Any<UserModel>(), Arg.Any<int>())
			.Returns(call => new AccessToken($"access-{call.ArgAt<int>(1)}", DateTime.UtcNow.AddMinutes(15)));
		_tokens.AddAsync(Arg.Any<NewRefreshToken>()).Returns(100);
		_codes.IsChannelSupported("email").Returns(true);
		_codes.SendAsync(default!, default!, default, default).ReturnsForAnyArgs(Result.Success());
		_codes.VerifyAsync(default!, default!, default, default!, default).ReturnsForAnyArgs(Result.Success());
		_hasher.Hash(Arg.Any<string>()).Returns(call => "hash:" + call.Arg<string>());
		_hasher.Verify(default!, default!).ReturnsForAnyArgs(call =>
			call.ArgAt<string>(0) == "hash:" + call.ArgAt<string>(1) ? PasswordCheck.Success : PasswordCheck.Failed);

		_service = new AuthService(_users, _identities, _tokens, _codes, _providers, _hasher, _tokenService, Options.Create(_options));
	}

	private static byte[] Hash(string token) => SHA256.HashData(Encoding.UTF8.GetBytes(token));

	private static UserCredentials Credentials(string? hash = "hash:" + Password, bool blocked = false) => new(1, "Ann", hash, blocked);

	[Theory]
	[InlineData(VerificationPurpose.LinkIdentity, "email", Email)]
	[InlineData(VerificationPurpose.Register, "phone", "+380501234567")]
	[InlineData(VerificationPurpose.Register, "email", "nope")]
	public async Task SendCode_Validates(VerificationPurpose purpose, string channel, string target)
	{
		var result = await _service.SendCodeAsync(new(channel, target, purpose));

		Assert.Equal(ResultErrorKind.Validation, result.ErrorKind);
		await _codes.DidNotReceiveWithAnyArgs().SendAsync(default!, default!, default, default);
	}

	[Theory]
	[InlineData(VerificationPurpose.Register, false, true)]
	[InlineData(VerificationPurpose.ResetPassword, true, true)]
	[InlineData(VerificationPurpose.ResetPassword, false, false)]
	public async Task SendCode_SendsOnlyWhenItMakesSense(VerificationPurpose purpose, bool exists, bool sends)
	{
		_identities.ExistsAsync("email", Email).Returns(exists);

		var result = await _service.SendCodeAsync(new("email", "A@B.com", purpose));

		Assert.True(result.Successful);
		await _codes.Received(sends ? 1 : 0).SendAsync("email", Email, purpose);
	}

	[Fact]
	public async Task SendCode_RejectsRegisteringATakenAddress()
	{
		_identities.ExistsAsync("email", Email).Returns(true);

		var result = await _service.SendCodeAsync(new("email", Email, VerificationPurpose.Register));

		Assert.Equal(ResultErrorKind.Conflict, result.ErrorKind);
	}

	private static RegisterRequest Register(string password = Password, string name = " Ann ", ClientInfo? client = null, string target = Email) =>
		new("email", target, "123456", password, name, client ?? Client);

	public static TheoryData<string?, string?, string?, string?> InvalidRegistrations => new()
	{
		{ null, "Ann", "Tests", null },
		{ "short", "Ann", "Tests", null },
		{ new string('p', 129), "Ann", "Tests", null },
		{ Password, " ", "Tests", null },
		{ Password, new string('n', 65), "Tests", null },
		{ Password, "Ann", " ", null },
		{ Password, "Ann", new string('c', 21), null },
		{ Password, "Ann", "Tests", new string('d', 129) },
	};

	[Theory]
	[MemberData(nameof(InvalidRegistrations))]
	public async Task Register_ValidatesInput(string? password, string? name, string? clientType, string? device)
	{
		var result = await _service.RegisterAsync(Register(password!, name!, new ClientInfo(clientType!, device)));

		Assert.Equal(ResultErrorKind.Validation, result.ErrorKind);
		await _users.DidNotReceiveWithAnyArgs().CreateWithIdentityAsync(default!, default, default!, default!);
	}

	[Fact]
	public async Task Register_RequiresClientAndValidTarget()
	{
		var noClient = await _service.RegisterAsync(new("email", Email, "1", Password, "Ann", null!));
		var badTarget = await _service.RegisterAsync(Register(target: "nope"));

		Assert.False(noClient.Successful);
		Assert.False(badTarget.Successful);
	}

	[Fact]
	public async Task Register_StopsOnWrongCode()
	{
		_codes.VerifyAsync(default!, default!, default, default!, default)
			.ReturnsForAnyArgs(Result.Failure("bad code", ResultErrorKind.Validation));

		var result = await _service.RegisterAsync(Register());

		Assert.Equal("bad code", result.ErrorMessage);
		await _users.DidNotReceiveWithAnyArgs().CreateWithIdentityAsync(default!, default, default!, default!);
	}

	[Fact]
	public async Task Register_CreatesAccountAndSignsIn()
	{
		_users.CreateWithIdentityAsync("Ann", "hash:" + Password, "email", Email).Returns(5);
		NewRefreshToken? stored = null;
		_tokens.AddAsync(Arg.Do<NewRefreshToken>(token => stored = token)).Returns(100);

		var result = await _service.RegisterAsync(Register());

		Assert.True(result.Successful);
		Assert.Equal(new UserModel(5, "Ann"), result.Value.User);
		Assert.Equal("access-100", result.Value.AccessToken);
		Assert.Equal(Hash(result.Value.RefreshToken), stored!.TokenHash);
		Assert.Equal(("Tests", "pc", 5), (stored.ClientType, stored.DeviceName, stored.UserId));
		Assert.Equal(_options.RefreshTokenLifetime, stored.ExpiresAt - stored.CreatedAt);
	}

	[Fact]
	public async Task Register_ReportsAddressTakenMeanwhile()
	{
		_users.CreateWithIdentityAsync(default!, default, default!, default!).ThrowsAsyncForAnyArgs(new DuplicateKeyException("dup"));

		var result = await _service.RegisterAsync(Register());

		Assert.Equal(ResultErrorKind.Conflict, result.ErrorKind);
	}

	[Fact]
	public async Task Login_SucceedsAndRecordsTheSignIn()
	{
		_users.GetCredentialsByIdentityAsync("email", Email).Returns(Credentials());

		var result = await _service.LoginAsync(new("A@b.com", Password, Client));

		Assert.True(result.Successful);
		await _identities.Received(1).TouchLastLoginAsync("email", Email);
		await _users.DidNotReceiveWithAnyArgs().UpdatePasswordHashAsync(default, default!);
	}

	[Fact]
	public async Task Login_UpgradesOutdatedHash()
	{
		_users.GetCredentialsByIdentityAsync("email", Email).Returns(Credentials());
		_hasher.Verify(default!, default!).ReturnsForAnyArgs(PasswordCheck.SuccessRehashNeeded);

		await _service.LoginAsync(new(Email, Password, Client));

		await _users.Received(1).UpdatePasswordHashAsync(1, "hash:" + Password);
	}

	[Theory]
	[InlineData("no-shape", Password, "hash:" + Password, false)]
	[InlineData("unknown@b.com", Password, "hash:" + Password, false)]
	[InlineData(Email, "wrong", "hash:" + Password, false)]
	[InlineData(Email, null, "hash:" + Password, false)]
	[InlineData(Email, Password, null, false)]
	[InlineData(Email, Password, "hash:" + Password, true)]
	public async Task Login_Rejects(string login, string? password, string? hash, bool blocked)
	{
		_users.GetCredentialsByIdentityAsync("email", Email).Returns(Credentials(hash, blocked));

		var result = await _service.LoginAsync(new(login, password!, Client));

		Assert.Equal(ResultErrorKind.Unauthorized, result.ErrorKind);
		await _tokens.DidNotReceiveWithAnyArgs().AddAsync(default!);
	}

	[Fact]
	public async Task Login_RequiresClientType()
	{
		var result = await _service.LoginAsync(new(Email, Password, new ClientInfo("", null)));

		Assert.Equal(ResultErrorKind.Validation, result.ErrorKind);
	}

	private IExternalAuthProvider Provider(Result<ExternalIdentity> outcome)
	{
		var provider = Substitute.For<IExternalAuthProvider>();
		provider.ValidateAsync("credential").Returns(outcome);
		_providers.Find("google").Returns(provider);
		return provider;
	}

	private static ExternalLoginRequest External(string? hint = null, string provider = "google") => new(provider, "credential", hint, Client);

	private void Identity(string? name) =>
		Provider(Result<ExternalIdentity>.Success(new ExternalIdentity("google", "g-1", name)));

	[Fact]
	public async Task External_RejectsBadClientUnknownProviderAndBadCredential()
	{
		_providers.Find("apple").Returns((IExternalAuthProvider?)null);
		Provider(Result<ExternalIdentity>.Failure("rejected", ResultErrorKind.Unauthorized));

		var badClient = await _service.LoginExternalAsync(new("google", "credential", null, null!));
		var unknown = await _service.LoginExternalAsync(External(provider: "apple"));
		var rejected = await _service.LoginExternalAsync(External());

		Assert.Equal(ResultErrorKind.Validation, badClient.ErrorKind);
		Assert.Equal(ResultErrorKind.Validation, unknown.ErrorKind);
		Assert.Equal(ResultErrorKind.Unauthorized, rejected.ErrorKind);
	}

	[Fact]
	public async Task External_SignsInAnExistingAccount()
	{
		Identity("Someone");
		_users.GetCredentialsByIdentityAsync("google", "g-1").Returns(Credentials(null));

		var result = await _service.LoginExternalAsync(External());

		Assert.Equal("Ann", result.Value.User.DisplayName);
		await _identities.Received(1).TouchLastLoginAsync("google", "g-1");
	}

	[Theory]
	[InlineData(" From provider ", "hint", "From provider")]
	[InlineData(null, " Hint ", "Hint")]
	[InlineData(" ", null, "User")]
	[InlineData(null, "  ", "User")]
	public async Task External_CreatesAccountWithTheBestName(string? fromProvider, string? hint, string expected)
	{
		Identity(fromProvider);
		_users.CreateWithIdentityAsync(expected, null, "google", "g-1").Returns(9);

		var result = await _service.LoginExternalAsync(External(hint));

		Assert.Equal(new UserModel(9, expected), result.Value.User);
	}

	[Fact]
	public async Task External_TruncatesLongNames()
	{
		Identity(new string('n', 100));

		var result = await _service.LoginExternalAsync(External());

		Assert.Equal(64, result.Value.User.DisplayName.Length);
	}

	[Fact]
	public async Task External_UsesTheAccountCreatedByAParallelSignIn()
	{
		Identity("Ann");
		_users.GetCredentialsByIdentityAsync("google", "g-1").Returns(null, Credentials(null));
		_users.CreateWithIdentityAsync(default!, default, default!, default!).ThrowsAsyncForAnyArgs(new DuplicateKeyException("dup"));

		var result = await _service.LoginExternalAsync(External());

		Assert.Equal(1, result.Value.User.Id);
	}

	[Fact]
	public async Task External_ThrowsWhenTheDuplicateCannotBeFound()
	{
		Identity("Ann");
		_users.CreateWithIdentityAsync(default!, default, default!, default!).ThrowsAsyncForAnyArgs(new DuplicateKeyException("dup"));

		await Assert.ThrowsAsync<InvalidOperationException>(() => _service.LoginExternalAsync(External()));
	}

	[Fact]
	public async Task External_RejectsBlockedAccount()
	{
		Identity("Ann");
		_users.GetCredentialsByIdentityAsync("google", "g-1").Returns(Credentials(null, blocked: true));

		var result = await _service.LoginExternalAsync(External());

		Assert.Equal(ResultErrorKind.Unauthorized, result.ErrorKind);
	}

	private void Stored(DateTime? revoked = null, int? replacedBy = null, DateTime? expires = null) =>
		_tokens.GetByHashAsync(Arg.Is<byte[]>(hash => hash.SequenceEqual(Hash("refresh"))))
			.Returns(new RefreshTokenInfo(3, 1, "Tests", "pc", expires ?? DateTime.UtcNow.AddDays(1), revoked, replacedBy));

	[Fact]
	public async Task Refresh_RotatesTheToken()
	{
		Stored();
		_users.GetCredentialsByIdAsync(1).Returns(Credentials());
		_tokens.RotateAsync(3, Arg.Any<NewRefreshToken>()).Returns(4);

		var result = await _service.RefreshAsync("refresh");

		Assert.True(result.Successful);
		Assert.NotEqual("refresh", result.Value.RefreshToken);
		Assert.Equal("access-4", result.Value.AccessToken);
		await _tokens.Received(1).RotateAsync(3, Arg.Is<NewRefreshToken>(token => token.ClientType == "Tests" && token.UserId == 1));
	}

	[Theory]
	[InlineData(null)]
	[InlineData(" ")]
	[InlineData("unknown")]
	public async Task Refresh_RejectsUnknownToken(string? token)
	{
		var result = await _service.RefreshAsync(token!);

		Assert.Equal(ResultErrorKind.Unauthorized, result.ErrorKind);
	}

	[Theory]
	[InlineData(true, 1)]
	[InlineData(false, 0)]
	public async Task Refresh_OfARevokedToken_KillsAllSessionsOnlyOnReplay(bool rotated, int revocations)
	{
		Stored(revoked: DateTime.UtcNow, replacedBy: rotated ? 4 : null);

		var result = await _service.RefreshAsync("refresh");

		Assert.False(result.Successful);
		await _tokens.Received(revocations).RevokeAllForUserAsync(1);
	}

	[Fact]
	public async Task Refresh_RejectsExpiredToken()
	{
		Stored(expires: DateTime.UtcNow.AddSeconds(-1));

		Assert.False((await _service.RefreshAsync("refresh")).Successful);
	}

	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public async Task Refresh_RevokesTheSessionOfAMissingOrBlockedAccount(bool blocked)
	{
		Stored();
		_users.GetCredentialsByIdAsync(1).Returns(blocked ? Credentials(blocked: true) : null);

		var result = await _service.RefreshAsync("refresh");

		Assert.False(result.Successful);
		await _tokens.Received(1).RevokeAsync(3);
	}

	[Fact]
	public async Task Refresh_FailsWhenAnotherRequestRotatedFirst()
	{
		Stored();
		_users.GetCredentialsByIdAsync(1).Returns(Credentials());
		_tokens.RotateAsync(3, Arg.Any<NewRefreshToken>()).Returns((int?)null);

		Assert.Equal(ResultErrorKind.Unauthorized, (await _service.RefreshAsync("refresh")).ErrorKind);
	}

	[Fact]
	public async Task Logout_RevokesOnlyKnownTokens()
	{
		Stored();

		await _service.LogoutAsync(" ");
		await _service.LogoutAsync("unknown");
		await _service.LogoutAsync("refresh");

		await _tokens.ReceivedWithAnyArgs(1).RevokeAsync(default);
		await _tokens.Received(1).RevokeAsync(3);
	}

	private static ResetPasswordRequest Reset(string password = Password, string target = Email) => new("email", target, "1", password);

	[Fact]
	public async Task ResetPassword_ReplacesTheHashAndEndsAllSessions()
	{
		_users.GetCredentialsByIdentityAsync("email", Email).Returns(Credentials());

		var result = await _service.ResetPasswordAsync(Reset("new-password"));

		Assert.True(result.Successful);
		await _users.Received(1).ReplacePasswordAsync(1, "hash:new-password", null);
	}

	[Fact]
	public async Task ResetPassword_Rejects()
	{
		var weak = await _service.ResetPasswordAsync(Reset("short"));
		var target = await _service.ResetPasswordAsync(Reset(target: "nope"));
		var noAccount = await _service.ResetPasswordAsync(Reset());

		_codes.VerifyAsync(default!, default!, default, default!, default)
			.ReturnsForAnyArgs(Result.Failure("bad code", ResultErrorKind.Validation));
		var code = await _service.ResetPasswordAsync(Reset());

		Assert.All([weak, target, noAccount, code], result => Assert.Equal(ResultErrorKind.Validation, result.ErrorKind));
		await _users.DidNotReceiveWithAnyArgs().ReplacePasswordAsync(default, default!, default);
	}

	[Theory]
	[InlineData("hash:old-password", "old-password")]
	[InlineData(null, null)]
	public async Task ChangePassword_KeepsTheCurrentSession(string? hash, string? current)
	{
		_users.GetCredentialsByIdAsync(1).Returns(Credentials(hash));

		var result = await _service.ChangePasswordAsync(new(1, current, "new-password", 8));

		Assert.True(result.Successful);
		await _users.Received(1).ReplacePasswordAsync(1, "hash:new-password", 8);
	}

	[Fact]
	public async Task ChangePassword_Rejects()
	{
		var weak = await _service.ChangePasswordAsync(new(1, Password, "short", 8));
		var missing = await _service.ChangePasswordAsync(new(2, Password, "new-password", 8));
		_users.GetCredentialsByIdAsync(1).Returns(Credentials());
		var wrong = await _service.ChangePasswordAsync(new(1, null, "new-password", 8));

		Assert.Equal(ResultErrorKind.Validation, weak.ErrorKind);
		Assert.Equal(ResultErrorKind.NotFound, missing.ErrorKind);
		Assert.Equal(ResultErrorKind.Validation, wrong.ErrorKind);
	}

	[Fact]
	public async Task RevokeAllSessions_Delegates()
	{
		await _service.RevokeAllSessionsAsync(4);

		await _tokens.Received(1).RevokeAllForUserAsync(4);
	}
}
