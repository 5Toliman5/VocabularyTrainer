using System.Globalization;
using VocabularyTrainer.Domain.Models;
using ClientModels = VocabularyTrainer.Client.Core.Models;

namespace VocabularyTrainer.UnitTests.DomainTests;

public class ModelTests
{
	[Theory]
	[InlineData("all")]
	[InlineData("ALL")]
	public void DictionaryScope_ParsesAllToken(string text)
	{
		Assert.True(DictionaryScope.TryParse(text, null, out var scope));
		Assert.True(scope.IsAll);
		Assert.Equal(DictionaryScope.All, scope);
	}

	[Fact]
	public void DictionaryScope_ParsesPositiveId()
	{
		var scope = DictionaryScope.Parse("42", CultureInfo.InvariantCulture);

		Assert.False(scope.IsAll);
		Assert.Equal(42, scope.DictionaryId);
		Assert.Equal("42", scope.ToString());
	}

	[Theory]
	[InlineData(null)]
	[InlineData("")]
	[InlineData("  ")]
	[InlineData("0")]
	[InlineData("-1")]
	[InlineData("abc")]
	[InlineData("1.5")]
	public void DictionaryScope_RejectsInvalidText(string? text)
	{
		Assert.False(DictionaryScope.TryParse(text, null, out _));
		Assert.Throws<FormatException>(() => DictionaryScope.Parse(text!, null));
	}

	[Fact]
	public void DictionaryScope_FromNullableId()
	{
		Assert.Equal(DictionaryScope.All, DictionaryScope.FromNullableId(null));
		Assert.Equal(DictionaryScope.Single(3), DictionaryScope.FromNullableId(3));
		Assert.Equal("all", DictionaryScope.All.ToString());
	}

	[Fact]
	public void ClientDictionaryScope_MatchesServerWireFormat()
	{
		Assert.Equal(DictionaryScope.All.ToString(), ClientModels.DictionaryScope.All.ToString());
		Assert.Equal(DictionaryScope.Single(7).ToString(), ClientModels.DictionaryScope.Single(7).ToString());
		Assert.True(ClientModels.DictionaryScope.FromNullableId(null).IsAll);
		Assert.Equal(7, ClientModels.DictionaryScope.FromNullableId(7).DictionaryId);
	}

	[Theory]
	[InlineData(0, 10, 1, 0, false, false)]
	[InlineData(11, 10, 1, 2, false, true)]
	[InlineData(11, 10, 2, 2, true, false)]
	[InlineData(10, 10, 1, 1, false, false)]
	[InlineData(5, 0, 1, 0, false, false)]
	public void PagedResult_ComputesPaging(int total, int size, int page, int pages, bool previous, bool next)
	{
		var server = new PagedResult<int>([], total, page, size);
		var client = new ClientModels.PagedResult<int>([], total, page, size);

		Assert.Equal((pages, previous, next), (server.TotalPages, server.HasPreviousPage, server.HasNextPage));
		Assert.Equal((pages, previous, next), (client.TotalPages, client.HasPreviousPage, client.HasNextPage));
	}

	[Theory]
	[InlineData(null, "Deck")]
	[InlineData("", "Deck")]
	[InlineData("de", "Deck (de)")]
	public void DictionaryDto_ToString(string? language, string expected)
	{
		Assert.Equal(expected, new DictionaryDto(1, "Deck", language, "Fsrs").ToString());
		Assert.Equal(expected, new ClientModels.DictionaryDto(1, "Deck", language, "Fsrs").ToString());
	}

	[Fact]
	public void PrimaryTranslation_PrefersTranslationKind()
	{
		var server = new WordDto { Translations = [new("hint", TranslationKind.Mnemonic), new("main")] };
		var client = new ClientModels.WordDto { Translations = [new("hint", ClientModels.TranslationKind.Mnemonic), new("main")] };

		Assert.Equal("main", server.PrimaryTranslation);
		Assert.Equal("main", client.PrimaryTranslation);
	}

	[Fact]
	public void PrimaryTranslation_FallsBackToFirstEntryOrEmpty()
	{
		var hintOnly = new WordDto { Translations = [new("hint", TranslationKind.Explanation)] };
		var clientHintOnly = new ClientModels.WordDto { Translations = [new("hint", ClientModels.TranslationKind.Explanation)] };

		Assert.Equal("hint", hintOnly.PrimaryTranslation);
		Assert.Equal("hint", clientHintOnly.PrimaryTranslation);
		Assert.Equal(string.Empty, new WordDto().PrimaryTranslation);
		Assert.Equal(string.Empty, new ClientModels.WordDto().PrimaryTranslation);
	}

	[Theory]
	[InlineData(null, "unknown")]
	[InlineData("  ", "unknown")]
	[InlineData("fr", "fr")]
	public void ResolveLanguage(string? code, string expected)
	{
		Assert.Equal(expected, WordConstants.ResolveLanguage(code));
	}
}
