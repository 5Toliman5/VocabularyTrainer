using global::Common;
using global::Common.Wrappers;
using NSubstitute.ExceptionExtensions;
using VocabularyTrainer.Application.Services;
using VocabularyTrainer.Domain.Exceptions;
using VocabularyTrainer.Domain.Models;
using VocabularyTrainer.Domain.Repositories;
using VocabularyTrainer.Domain.Services;

namespace VocabularyTrainer.UnitTests.ApplicationTests;

public class DictionaryServiceTests
{
	private readonly IDictionaryRepository _repository = Substitute.For<IDictionaryRepository>();
	private readonly ITrainingAlgorithmRegistry _registry = Substitute.For<ITrainingAlgorithmRegistry>();
	private readonly IAlgorithmRepository _algorithms = Substitute.For<IAlgorithmRepository>();
	private readonly DictionaryService _service;

	public DictionaryServiceTests()
	{
		_registry.IsKnown("Fsrs").Returns(true);
		var fsrs = Substitute.For<IWordTrainingAlgorithm>();
		fsrs.Info.Returns(new AlgorithmInfo("Fsrs", "FSRS", "", AlgorithmCost.Free, [ReviewGrade.Good]) { HasSchedule = true });
		_registry.GetByCode("Fsrs").Returns(fsrs);
		_algorithms.GetIdByCodeAsync("Fsrs").Returns(7);
		_service = new DictionaryService(_repository, _registry, _algorithms);
	}

	private static AddDictionaryRequest Add(string name = "Deck", string? language = "de", string algorithm = "Fsrs", int? color = 0xFF) =>
		new(1, name, language, algorithm, color);

	private static UpdateDictionaryRequest Update(string name = "Deck", string algorithm = "Fsrs") =>
		new(3, 1, name, "de", algorithm);

	[Fact]
	public async Task Add_ReturnsCreatedDictionary()
	{
		var request = Add();
		_repository.AddAsync(request, 7).Returns(11);

		var result = await _service.AddAsync(request);

		Assert.True(result.Successful);
		Assert.Equal(new DictionaryDto(11, "Deck", "de", "Fsrs", 0, 0xFF) { HasSchedule = true }, result.Value);
	}

	public static TheoryData<string?, string?, int?> InvalidDetails => new()
	{
		{ null, "de", null },
		{ "  ", "de", null },
		{ new string('n', ValidationLimits.DictionaryNameLength + 1), "de", null },
		{ "Deck", new string('l', ValidationLimits.LanguageCodeLength + 1), null },
		{ "Deck", "de", -1 },
		{ "Deck", "de", ValidationLimits.MaxColorRgb + 1 },
	};

	[Theory]
	[MemberData(nameof(InvalidDetails))]
	public async Task Add_RejectsInvalidDetails(string? name, string? language, int? color)
	{
		var result = await _service.AddAsync(Add(name!, language, color: color));

		AssertFailure(result, ResultErrorKind.Validation, ErrorCodes.Dictionary.InvalidDetails);
		await _repository.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
	}

	[Theory]
	[InlineData(null)]
	[InlineData("")]
	[InlineData("Unknown")]
	public async Task Add_RejectsUnknownAlgorithm(string? code)
	{
		var result = await _service.AddAsync(Add(algorithm: code!));

		AssertFailure(result, ResultErrorKind.Validation, ErrorCodes.Dictionary.UnknownAlgorithm);
	}

	[Fact]
	public async Task Add_RejectsAlgorithmMissingFromTheDatabase()
	{
		_registry.IsKnown("WeightBased").Returns(true);
		_algorithms.GetIdByCodeAsync("WeightBased").Returns((int?)null);

		var result = await _service.AddAsync(Add(algorithm: "WeightBased"));

		AssertFailure(result, ResultErrorKind.Validation, ErrorCodes.Dictionary.UnknownAlgorithm);
	}

	public static TheoryData<Exception, ResultErrorKind, string?> SaveFailures => new()
	{
		{ new DuplicateKeyException("dup"), ResultErrorKind.Conflict, ErrorCodes.Dictionary.AlreadyExists },
		{ new DomainValidationException("bad"), ResultErrorKind.Validation, null },
		{ new EntityNotFoundException("gone"), ResultErrorKind.NotFound, ErrorCodes.Dictionary.NotFound },
	};

	[Theory]
	[MemberData(nameof(SaveFailures))]
	public async Task Add_TranslatesRepositoryFailures(Exception exception, ResultErrorKind kind, string? code)
	{
		_repository.AddAsync(Arg.Any<AddDictionaryRequest>(), 7).ThrowsAsync(exception);

		AssertFailure(await _service.AddAsync(Add()), kind, code);
	}

	[Theory]
	[MemberData(nameof(SaveFailures))]
	public async Task Update_TranslatesRepositoryFailures(Exception exception, ResultErrorKind kind, string? code)
	{
		_repository.UpdateAsync(Arg.Any<UpdateDictionaryRequest>(), 7).ThrowsAsync(exception);

		AssertFailure(await _service.UpdateAsync(Update()), kind, code);
	}

	[Fact]
	public async Task Update_Succeeds()
	{
		_repository.UpdateAsync(Arg.Any<UpdateDictionaryRequest>(), 7).Returns(1);

		Assert.True((await _service.UpdateAsync(Update())).Successful);
	}

	[Fact]
	public async Task Update_ReportsMissingDictionary()
	{
		AssertFailure(await _service.UpdateAsync(Update()), ResultErrorKind.NotFound, ErrorCodes.Dictionary.NotFound);
	}

	[Fact]
	public async Task Update_ValidatesFirst()
	{
		AssertFailure(await _service.UpdateAsync(Update(name: "")), ResultErrorKind.Validation, ErrorCodes.Dictionary.InvalidDetails);
	}

	[Fact]
	public async Task Delete_MapsOutcomes()
	{
		_repository.DeleteAsync(1, 1).Returns(true);
		_repository.DeleteAsync(2, 1).Returns(false);
		_repository.DeleteAsync(3, 1).ThrowsAsync(new DomainValidationException("last"));

		Assert.True((await _service.DeleteAsync(1, 1)).Successful);
		AssertFailure(await _service.DeleteAsync(2, 1), ResultErrorKind.NotFound, ErrorCodes.Dictionary.NotFound);
		AssertFailure(await _service.DeleteAsync(3, 1), ResultErrorKind.Conflict, ErrorCodes.Dictionary.LastRemaining);
	}

	[Fact]
	public async Task Queries_ArePassedThrough()
	{
		var deck = new DictionaryDto(1, "Deck", null, "Fsrs");
		_repository.GetAllAsync(4).Returns([deck]);
		_repository.GetByIdAsync(1, 4).Returns(deck);

		var expected = deck with { HasSchedule = true };
		Assert.Equal(expected, Assert.Single(await _service.GetAllAsync(4)));
		Assert.Equal(expected, await _service.GetByIdAsync(1, 4));
	}

	[Fact]
	public async Task Add_TrimsTheNameAndDropsABlankLanguage()
	{
		_repository.AddAsync(Arg.Any<AddDictionaryRequest>(), 7).Returns(11);

		var result = await _service.AddAsync(Add(name: "  Deck ", language: "  "));

		Assert.Equal(("Deck", (string?)null), (result.Value.Name, result.Value.LanguageCode));
		await _repository.Received(1).AddAsync(Arg.Is<AddDictionaryRequest>(sent => sent.Name == "Deck" && sent.LanguageCode == null), 7);
	}

	[Fact]
	public async Task Add_RejectsANegativeCardBack()
	{
		var result = await _service.AddAsync(Add() with { CardBack = -1 });

		AssertFailure(result, ResultErrorKind.Validation, ErrorCodes.Dictionary.InvalidDetails);
	}

	private static void AssertFailure(IResult result, ResultErrorKind kind, string? code)
	{
		Assert.False(result.Successful);
		Assert.Equal(kind, result.ErrorKind);
		Assert.Equal(code, result.ErrorCode);
	}
}
