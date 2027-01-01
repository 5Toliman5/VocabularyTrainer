using global::Common.Wrappers;
using NSubstitute.ExceptionExtensions;
using VocabularyTrainer.Application.Services;
using VocabularyTrainer.Domain.Exceptions;
using VocabularyTrainer.Domain.Models;
using VocabularyTrainer.Domain.Models.Auth;
using VocabularyTrainer.Domain.Repositories;
using VocabularyTrainer.Domain.Services;

namespace VocabularyTrainer.UnitTests.ApplicationTests;

public class UserServiceTests
{
	private readonly IUserRepository _users = Substitute.For<IUserRepository>();
	private readonly IUserIdentityRepository _identities = Substitute.For<IUserIdentityRepository>();
	private readonly IVerificationCodeService _codes = Substitute.For<IVerificationCodeService>();
	private readonly UserService _service;

	public UserServiceTests()
	{
		_codes.IsChannelSupported("email").Returns(true);
		_codes.SendAsync(default!, default!, default, default).ReturnsForAnyArgs(Result.Success());
		_codes.VerifyAsync(default!, default!, default, default!, default).ReturnsForAnyArgs(Result.Success());
		_service = new UserService(_users, _identities, _codes);
	}

	[Fact]
	public async Task GetById()
	{
		_users.GetByIdAsync(1).Returns(new UserModel(1, "Ann"));

		Assert.Equal("Ann", (await _service.GetByIdAsync(1)).Value.DisplayName);
		Assert.Equal(ResultErrorKind.NotFound, (await _service.GetByIdAsync(2)).ErrorKind);
	}

	[Fact]
	public async Task UpdateDisplayName()
	{
		_users.UpdateDisplayNameAsync(1, "Ann").Returns(1);

		var saved = await _service.UpdateDisplayNameAsync(1, "  Ann ");
		var missing = await _service.UpdateDisplayNameAsync(2, "Ann");
		var blank = await _service.UpdateDisplayNameAsync(1, " ");

		Assert.Equal(new UserModel(1, "Ann"), saved.Value);
		Assert.Equal(ResultErrorKind.NotFound, missing.ErrorKind);
		Assert.Equal(ResultErrorKind.Validation, blank.ErrorKind);
	}

	[Fact]
	public async Task GetIdentities_Delegates()
	{
		_identities.GetByUserAsync(1).Returns([new UserIdentityDto(1, "email", "a@b.com", DateTime.UtcNow, null)]);

		Assert.Single(await _service.GetIdentitiesAsync(1));
	}

	[Fact]
	public async Task SendLinkCode_SendsToTheNormalizedAddress()
	{
		var result = await _service.SendLinkCodeAsync(1, "email", "New@B.com");

		Assert.True(result.Successful);
		await _codes.Received(1).SendAsync("email", "new@b.com", VerificationPurpose.LinkIdentity, 1);
	}

	[Fact]
	public async Task SendLinkCode_Rejects()
	{
		_identities.ExistsAsync("email", "taken@b.com").Returns(true);

		Assert.Equal(ResultErrorKind.Validation, (await _service.SendLinkCodeAsync(1, "phone", "+380501234567")).ErrorKind);
		Assert.Equal(ResultErrorKind.Validation, (await _service.SendLinkCodeAsync(1, "email", "nope")).ErrorKind);
		Assert.Equal(ResultErrorKind.Conflict, (await _service.SendLinkCodeAsync(1, "email", "taken@b.com")).ErrorKind);
	}

	[Fact]
	public async Task LinkIdentity_AddsTheVerifiedAddress()
	{
		_identities.AddAsync(1, "email", "a@b.com").Returns(12);

		var result = await _service.LinkIdentityAsync(new(1, "email", "A@b.com", "123456"));

		Assert.Equal((12, "a@b.com"), (result.Value.Id, result.Value.ProviderKey));
		await _codes.Received(1).VerifyAsync("email", "a@b.com", VerificationPurpose.LinkIdentity, "123456", 1);
	}

	[Fact]
	public async Task LinkIdentity_Rejects()
	{
		var badTarget = await _service.LinkIdentityAsync(new(1, "email", "nope", "1"));

		_identities.AddAsync(default, default!, default!).ThrowsAsyncForAnyArgs(new DuplicateKeyException("dup"));
		var taken = await _service.LinkIdentityAsync(new(1, "email", "a@b.com", "1"));

		_codes.VerifyAsync(default!, default!, default, default!, default)
			.ReturnsForAnyArgs(Result.Failure("bad", ResultErrorKind.Validation));
		var badCode = await _service.LinkIdentityAsync(new(1, "email", "a@b.com", "1"));

		Assert.Equal(ResultErrorKind.Validation, badTarget.ErrorKind);
		Assert.Equal(ResultErrorKind.Conflict, taken.ErrorKind);
		Assert.Equal("bad", badCode.ErrorMessage);
	}

	[Fact]
	public async Task Unlink()
	{
		_identities.GetByUserAsync(1).Returns([new UserIdentityDto(3, "email", "a@b.com", DateTime.UtcNow, null)]);
		_identities.DeleteUnlessLastAsync(3, 1).Returns(1, 0);

		Assert.True((await _service.UnlinkIdentityAsync(1, 3)).Successful);
		Assert.Equal(ResultErrorKind.Validation, (await _service.UnlinkIdentityAsync(1, 3)).ErrorKind);
		Assert.Equal(ResultErrorKind.NotFound, (await _service.UnlinkIdentityAsync(1, 4)).ErrorKind);
	}
}
