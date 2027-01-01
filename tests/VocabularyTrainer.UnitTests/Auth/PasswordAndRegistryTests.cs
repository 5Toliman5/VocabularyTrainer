using Microsoft.AspNetCore.Identity;
using VocabularyTrainer.Application.Services.Auth;
using VocabularyTrainer.Domain.Models.Auth;
using VocabularyTrainer.Domain.Repositories;
using VocabularyTrainer.Domain.Services;
using Hasher = VocabularyTrainer.Application.Services.Auth.PasswordHasher;

namespace VocabularyTrainer.UnitTests.AuthTests;

public class PasswordHasherTests
{
	private readonly Hasher _hasher = new();

	[Fact]
	public void Hash_IsSaltedAndVerifiable()
	{
		var first = _hasher.Hash("secret-password");
		var second = _hasher.Hash("secret-password");

		Assert.NotEqual(first, second);
		Assert.DoesNotContain("secret-password", first);
		Assert.Equal(PasswordCheck.Success, _hasher.Verify(first, "secret-password"));
		Assert.Equal(PasswordCheck.Failed, _hasher.Verify(first, "Secret-password"));
	}

	[Fact]
	public void Verify_FlagsOutdatedFormat()
	{
		var options = Microsoft.Extensions.Options.Options.Create(
			new PasswordHasherOptions { CompatibilityMode = PasswordHasherCompatibilityMode.IdentityV2 });
		var legacy = new PasswordHasher<object>(options).HashPassword(new object(), "secret-password");

		Assert.Equal(PasswordCheck.SuccessRehashNeeded, _hasher.Verify(legacy, "secret-password"));
	}
}

public class ExternalAuthProviderRegistryTests
{
	[Fact]
	public void Find_IgnoresCaseAndReturnsNullForUnknown()
	{
		var provider = Substitute.For<IExternalAuthProvider>();
		provider.Code.Returns("google");
		var registry = new ExternalAuthProviderRegistry([provider]);

		Assert.Same(provider, registry.Find("GOOGLE"));
		Assert.Null(registry.Find("apple"));
		Assert.Null(registry.Find(null!));
	}
}

public class AuthMaintenanceServiceTests
{
	[Fact]
	public async Task Purge_KeepsADayOfExpiredRows()
	{
		var codes = Substitute.For<IVerificationCodeRepository>();
		var tokens = Substitute.For<IRefreshTokenRepository>();
		DateTime threshold = default;
		codes.DeleteExpiredBeforeAsync(Arg.Do<DateTime>(value => threshold = value)).Returns(2);
		tokens.DeleteExpiredBeforeAsync(Arg.Any<DateTime>()).Returns(3);

		var result = await new AuthMaintenanceService(codes, tokens).PurgeExpiredAsync();

		Assert.Equal(new AuthPurgeResult(2, 3), result);
		Assert.InRange(DateTime.UtcNow - threshold, TimeSpan.FromHours(23.9), TimeSpan.FromHours(24.1));
	}
}

public class EmailVerificationCodeSenderTests
{
	[Theory]
	[InlineData(VerificationPurpose.Register)]
	[InlineData(VerificationPurpose.ResetPassword)]
	[InlineData(VerificationPurpose.LinkIdentity)]
	[InlineData((VerificationPurpose)99)]
	public async Task Send_PutsTheCodeInSubjectAndBothBodies(VerificationPurpose purpose)
	{
		var email = Substitute.For<IEmailSender>();
		EmailMessage? sent = null;
		email.SendAsync(Arg.Do<EmailMessage>(message => sent = message)).Returns(Task.CompletedTask);
		var sender = new EmailVerificationCodeSender(email);

		await sender.SendAsync("a@b.com", "123456", purpose, TimeSpan.FromSeconds(90));

		Assert.Equal(IdentityProviders.Email, sender.Channel);
		Assert.NotNull(sent);
		Assert.Equal("a@b.com", sent.To);
		Assert.Contains("123456", sent.Subject);
		Assert.Contains("123456", sent.TextBody);
		Assert.Contains("123456", sent.HtmlBody);
		Assert.Contains("2", sent.TextBody.Replace("123456", ""));
	}
}
