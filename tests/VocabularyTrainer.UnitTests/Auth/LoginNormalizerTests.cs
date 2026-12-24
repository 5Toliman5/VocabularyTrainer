using VocabularyTrainer.Application.Services.Auth;
using VocabularyTrainer.Domain.Models.Auth;

namespace VocabularyTrainer.UnitTests.AuthTests;

public class LoginNormalizerTests
{
	[Theory]
	[InlineData("User@Example.COM", "user@example.com")]
	[InlineData("  a.b+tag@mail.co.uk  ", "a.b+tag@mail.co.uk")]
	public void Email_IsTrimmedAndLowerCased(string input, string expected)
	{
		Assert.True(LoginNormalizer.TryNormalize(IdentityProviders.Email, input, out var normalized));
		Assert.Equal(expected, normalized);
	}

	[Theory]
	[InlineData(null)]
	[InlineData("")]
	[InlineData("plain")]
	[InlineData("a@localhost")]
	[InlineData("Name <a@b.com>")]
	[InlineData("a@@b.com")]
	public void Email_RejectsInvalid(string? input)
	{
		Assert.False(LoginNormalizer.TryNormalizeEmail(input!, out var normalized));
		Assert.Null(normalized);
	}

	[Fact]
	public void Email_RejectsTooLong()
	{
		Assert.False(LoginNormalizer.TryNormalizeEmail(new string('a', 250) + "@b.com", out _));
	}

	[Theory]
	[InlineData("+380 (50) 123-45.67", "+380501234567")]
	[InlineData(" +12345678 ", "+12345678")]
	[InlineData("+123456789012345", "+123456789012345")]
	public void Phone_IsReducedToE164(string input, string expected)
	{
		Assert.True(LoginNormalizer.TryNormalize(IdentityProviders.Phone, input, out var normalized));
		Assert.Equal(expected, normalized);
	}

	[Theory]
	[InlineData(null)]
	[InlineData(" ")]
	[InlineData("380501234567")]
	[InlineData("+1234567")]
	[InlineData("+1234567890123456")]
	[InlineData("+1234abcd5678")]
	public void Phone_RejectsInvalid(string? input)
	{
		Assert.False(LoginNormalizer.TryNormalizePhone(input!, out _));
	}

	[Theory]
	[InlineData(IdentityProviders.Google)]
	[InlineData("EMAIL")]
	[InlineData(null)]
	public void UnknownChannel_IsRejected(string? channel)
	{
		Assert.False(LoginNormalizer.TryNormalize(channel!, "a@b.com", out _));
	}

	[Theory]
	[InlineData("A@B.com", IdentityProviders.Email, "a@b.com")]
	[InlineData("+38 050 123 45 67", IdentityProviders.Phone, "+380501234567")]
	public void ResolveLogin_PicksProviderByShape(string login, string provider, string key)
	{
		Assert.True(LoginNormalizer.TryResolveLogin(login, out var actualProvider, out var actualKey));
		Assert.Equal((provider, key), (actualProvider, actualKey));
	}

	[Fact]
	public void ResolveLogin_RejectsNull()
	{
		Assert.False(LoginNormalizer.TryResolveLogin(null!, out _, out _));
	}
}
