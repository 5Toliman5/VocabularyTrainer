using System.Globalization;
using VocabularyTrainer.Domain.Models;
using ClientModels = VocabularyTrainer.Client.Core.Models;

namespace VocabularyTrainer.UnitTests.DomainTests;

public class ModelTests
{
	[Theory]
	[InlineData("all")]
	[InlineData("ALL")]
	public void DeckScope_ParsesAllToken(string text)
	{
		Assert.True(DeckScope.TryParse(text, null, out var scope));
		Assert.True(scope.IsAll);
		Assert.Equal(DeckScope.All, scope);
	}

	[Fact]
	public void DeckScope_ParsesPositiveId()
	{
		var scope = DeckScope.Parse("42", CultureInfo.InvariantCulture);

		Assert.False(scope.IsAll);
		Assert.Equal(42, scope.DeckId);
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
	public void DeckScope_RejectsInvalidText(string? text)
	{
		Assert.False(DeckScope.TryParse(text, null, out _));
		Assert.Throws<FormatException>(() => DeckScope.Parse(text!, null));
	}

	[Fact]
	public void DeckScope_FromNullableId()
	{
		Assert.Equal(DeckScope.All, DeckScope.FromNullableId(null));
		Assert.Equal(DeckScope.Single(3), DeckScope.FromNullableId(3));
		Assert.Equal("all", DeckScope.All.ToString());
	}

	[Fact]
	public void ClientDeckScope_MatchesServerWireFormat()
	{
		Assert.Equal(DeckScope.All.ToString(), ClientModels.DeckScope.All.ToString());
		Assert.Equal(DeckScope.Single(7).ToString(), ClientModels.DeckScope.Single(7).ToString());
		Assert.True(ClientModels.DeckScope.FromNullableId(null).IsAll);
		Assert.Equal(7, ClientModels.DeckScope.FromNullableId(7).DeckId);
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
	public void DeckDto_ToString(string? language, string expected)
	{
		Assert.Equal(expected, new DeckDto(1, "Deck", language, "Fsrs").ToString());
		Assert.Equal(expected, new ClientModels.DeckDto(1, "Deck", language, "Fsrs").ToString());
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
