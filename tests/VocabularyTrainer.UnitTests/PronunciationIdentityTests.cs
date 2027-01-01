using VocabularyTrainer.Domain.Models.Pronunciation;

namespace VocabularyTrainer.UnitTests;

public class PronunciationIdentityTests
{
	[Fact]
	public void SameExactInputHasSameIdentityAcrossUsers()
	{
		var first = PronunciationIdentity.Create("book", "en-US", "kokoro", "af_heart", "1", "wav-24k");
		var second = PronunciationIdentity.Create("book", "en-US", "kokoro", "af_heart", "1", "wav-24k");
		Assert.Equal(first.IdentityBytes, second.IdentityBytes);
		Assert.Equal(first.CacheKey, second.CacheKey);
	}

	[Theory]
	[InlineData("Book", "en-US", "af_heart", "1")]
	[InlineData("book ", "en-US", "af_heart", "1")]
	[InlineData("book", "en-GB", "af_heart", "1")]
	[InlineData("book", "en-US", "other", "1")]
	[InlineData("book", "en-US", "af_heart", "2")]
	public void DistinctInputDoesNotReuseIdentity(string text, string locale, string voice, string version)
	{
		var baseline = PronunciationIdentity.Create("book", "en-US", "kokoro", "af_heart", "1", "wav-24k");
		var changed = PronunciationIdentity.Create(text, locale, "kokoro", voice, version, "wav-24k");
		Assert.NotEqual(baseline.IdentityBytes, changed.IdentityBytes);
		Assert.NotEqual(baseline.CacheKey, changed.CacheKey);
	}

	[Fact]
	public void LengthPrefixesDistinguishAmbiguousConcatenation()
	{
		var first = PronunciationIdentity.Create("ab", "c", "d", "e", "f", "g");
		var second = PronunciationIdentity.Create("a", "bc", "d", "e", "f", "g");
		Assert.NotEqual(first.IdentityBytes, second.IdentityBytes);
	}
}
