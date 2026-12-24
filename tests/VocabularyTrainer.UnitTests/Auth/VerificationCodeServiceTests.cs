using global::Common;
using global::Common.Wrappers;
using Microsoft.Extensions.Options;
using NSubstitute.ExceptionExtensions;
using VocabularyTrainer.Application.Services.Auth;
using VocabularyTrainer.Domain.Models.Auth;
using VocabularyTrainer.Domain.Repositories;
using VocabularyTrainer.Domain.Services;

namespace VocabularyTrainer.UnitTests.AuthTests;

public class VerificationCodeServiceTests
{
	private readonly IVerificationCodeRepository _repository = Substitute.For<IVerificationCodeRepository>();
	private readonly IVerificationCodeSender _sender = Substitute.For<IVerificationCodeSender>();
	private readonly AuthOptions _options = new();
	private readonly VerificationCodeService _service;
	private NewVerificationCode? _reserved;
	private string? _sentCode;

	public VerificationCodeServiceTests()
	{
		_sender.Channel.Returns("email");
		_sender.SendAsync(Arg.Any<string>(), Arg.Do<string>(code => _sentCode = code), Arg.Any<VerificationPurpose>(), Arg.Any<TimeSpan>())
			.Returns(Task.CompletedTask);
		_repository.TryReserveAsync(Arg.Do<NewVerificationCode>(code => _reserved = code), Arg.Any<TimeSpan>(), Arg.Any<int>())
			.Returns(7);
		_service = new VerificationCodeService(_repository, [_sender], Options.Create(_options));
	}

	private async Task IssueAsync(VerificationPurpose purpose = VerificationPurpose.Register, int? userId = null)
	{
		var result = await _service.SendAsync("email", "a@b.com", purpose, userId);
		Assert.True(result.Successful);

		_repository.GetLatestAsync("email", "a@b.com", Arg.Any<VerificationPurpose>())
			.Returns(Stored());
		_repository.ConsumeAsync(7, _options.VerificationCodeMaxAttempts).Returns(true);
	}

	private VerificationCodeInfo Stored(int attempts = 0, DateTime? consumed = null, DateTime? expires = null) =>
		new(7, _reserved!.CodeHash, _reserved.CreatedAt, expires ?? _reserved.ExpiresAt, attempts, consumed);

	[Fact]
	public void IsChannelSupported()
	{
		Assert.True(_service.IsChannelSupported("email"));
		Assert.False(_service.IsChannelSupported("phone"));
		Assert.False(_service.IsChannelSupported(null!));
	}

	[Fact]
	public async Task Send_ReservesAHashedSixDigitCodeAndDeliversIt()
	{
		await IssueAsync();

		Assert.Matches(@"^\d{6}$", _sentCode);
		Assert.Equal(32, _reserved!.CodeHash.Length);
		Assert.Equal(_options.VerificationCodeLifetime, _reserved.ExpiresAt - _reserved.CreatedAt);
		await _repository.Received().TryReserveAsync(Arg.Any<NewVerificationCode>(), _options.VerificationCodeResendCooldown, _options.VerificationCodesPerHour);
	}

	[Theory]
	[InlineData(null)]
	[InlineData("phone")]
	public async Task Send_RejectsUnsupportedChannel(string? channel)
	{
		var result = await _service.SendAsync(channel!, "x", VerificationPurpose.Register);

		Assert.Equal(ResultErrorKind.Validation, result.ErrorKind);
		Assert.Null(_reserved);
	}

	[Fact]
	public async Task Send_ReportsRateLimit()
	{
		_repository.TryReserveAsync(Arg.Any<NewVerificationCode>(), Arg.Any<TimeSpan>(), Arg.Any<int>()).Returns((int?)null);

		var result = await _service.SendAsync("email", "a@b.com", VerificationPurpose.Register);

		Assert.Equal(ResultErrorKind.TooManyRequests, result.ErrorKind);
		Assert.Equal(ErrorCodes.Auth.CodeRateLimited, result.ErrorCode);
		Assert.Null(_sentCode);
	}

	[Fact]
	public async Task Send_ReleasesTheReservationWhenDeliveryFails()
	{
		_sender.SendAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<VerificationPurpose>(), Arg.Any<TimeSpan>())
			.ThrowsAsync(new IOException("smtp down"));

		await Assert.ThrowsAsync<IOException>(() => _service.SendAsync("email", "a@b.com", VerificationPurpose.Register));

		await _repository.Received(1).DeleteAsync(7);
	}

	[Theory]
	[InlineData(VerificationPurpose.Register, null)]
	[InlineData(VerificationPurpose.LinkIdentity, 5)]
	public async Task Verify_AcceptsTheIssuedCodeOnce(VerificationPurpose purpose, int? userId)
	{
		await IssueAsync(purpose, userId);

		var result = await _service.VerifyAsync("email", "a@b.com", purpose, $" {_sentCode} ", userId);

		Assert.True(result.Successful);
		await _repository.Received(1).ConsumeAsync(7, _options.VerificationCodeMaxAttempts);
	}

	[Theory]
	[InlineData(VerificationPurpose.Register, VerificationPurpose.ResetPassword, null, null)]
	[InlineData(VerificationPurpose.LinkIdentity, VerificationPurpose.LinkIdentity, 5, 6)]
	public async Task Verify_CodeIsBoundToPurposeAndUser(VerificationPurpose issued, VerificationPurpose presented, int? issuedFor, int? presentedBy)
	{
		await IssueAsync(issued, issuedFor);

		var result = await _service.VerifyAsync("email", "a@b.com", presented, _sentCode!, presentedBy);

		Assert.False(result.Successful);
		await _repository.Received(1).IncrementAttemptsAsync(7, _options.VerificationCodeMaxAttempts);
	}

	[Theory]
	[InlineData(null)]
	[InlineData("  ")]
	public async Task Verify_RequiresACode(string? code)
	{
		var result = await _service.VerifyAsync("email", "a@b.com", VerificationPurpose.Register, code!);

		Assert.Equal(ResultErrorKind.Validation, result.ErrorKind);
		await _repository.DidNotReceiveWithAnyArgs().GetLatestAsync(default!, default!, default);
	}

	[Fact]
	public async Task Verify_RejectsWhenNothingWasIssued()
	{
		var result = await _service.VerifyAsync("email", "a@b.com", VerificationPurpose.Register, "000000");

		Assert.Equal(ResultErrorKind.Validation, result.ErrorKind);
	}

	[Theory]
	[InlineData("consumed")]
	[InlineData("expired")]
	[InlineData("exhausted")]
	[InlineData("raced")]
	public async Task Verify_RejectsUnusableCode(string state)
	{
		await IssueAsync();
		var stored = state switch
		{
			"consumed" => Stored(consumed: DateTime.UtcNow),
			"expired" => Stored(expires: DateTime.UtcNow.AddSeconds(-1)),
			"exhausted" => Stored(attempts: _options.VerificationCodeMaxAttempts),
			_ => Stored(),
		};
		_repository.GetLatestAsync("email", "a@b.com", VerificationPurpose.Register).Returns(stored);
		_repository.ConsumeAsync(7, Arg.Any<int>()).Returns(false);

		var result = await _service.VerifyAsync("email", "a@b.com", VerificationPurpose.Register, _sentCode!);

		Assert.False(result.Successful);
		Assert.Equal(state == "exhausted" ? ResultErrorKind.TooManyRequests : ResultErrorKind.Validation, result.ErrorKind);
	}
}
