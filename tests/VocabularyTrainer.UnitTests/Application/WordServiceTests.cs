using global::Common;
using global::Common.Wrappers;
using NSubstitute.ExceptionExtensions;
using VocabularyTrainer.Application.Services;
using VocabularyTrainer.Domain.Exceptions;
using VocabularyTrainer.Domain.Models;
using VocabularyTrainer.Domain.Repositories;

namespace VocabularyTrainer.UnitTests.ApplicationTests;

public class WordServiceTests
{
	private readonly IWordRepository _repository = Substitute.For<IWordRepository>();
	private readonly WordService _service;

	public WordServiceTests() => _service = new WordService(_repository);

	private static AddWordRequest Add(string value = "word", params WordTranslationDto[] entries) =>
		new(value, entries.Length > 0 ? entries : [new WordTranslationDto("перевод")], 1, 2);

	private static UpdateWordRequest Update(DateTime? version = null, string value = "word") =>
		new(5, 1, value, [new WordTranslationDto("перевод")], version ?? DateTime.UtcNow);

	[Theory]
	[InlineData("  Café  ", "cafe")]
	[InlineData("Hello \t  World", "hello world")]
	[InlineData("ÄPFEL", "apfel")]
	[InlineData("ёж", "еж")]
	public async Task Add_PassesNormalizedTextToRepository(string value, string normalized)
	{
		_repository.AddAsync(Arg.Any<AddWordRequest>(), Arg.Any<string>()).Returns(9);

		var result = await _service.AddAsync(Add(value));

		Assert.True(result.Successful);
		Assert.Equal(9, result.Value);
		await _repository.Received(1).AddAsync(Arg.Any<AddWordRequest>(), normalized);
	}

	[Fact]
	public async Task Add_TrimsTheWordAndItsEntries()
	{
		await _service.AddAsync(Add("  Cat  ", new WordTranslationDto("  кот ")));

		await _repository.Received(1).AddAsync(
			Arg.Is<AddWordRequest>(sent => sent.Value == "Cat" && sent.Translations[0].Text == "кот"), "cat");
	}

	[Theory]
	[InlineData(null)]
	[InlineData("")]
	[InlineData("   ")]
	public async Task Add_RejectsBlankValue(string? value)
	{
		var result = await _service.AddAsync(Add(value!));

		AssertFailure(result, ResultErrorKind.Validation, ErrorCodes.Word.InvalidValue);
		await _repository.DidNotReceiveWithAnyArgs().AddAsync(default!, default!);
	}

	[Fact]
	public async Task Add_AcceptsValueAtTheLimitAndRejectsLonger()
	{
		var atLimit = await _service.AddAsync(Add(new string('a', ValidationLimits.WordLength)));
		var over = await _service.AddAsync(Add(new string('a', ValidationLimits.WordLength + 1)));

		Assert.True(atLimit.Successful);
		AssertFailure(over, ResultErrorKind.Validation, ErrorCodes.Word.InvalidValue);
	}

	[Fact]
	public async Task Add_RejectsValueThatNormalizesToNothing()
	{
		// A lone combining mark is not white space, yet nothing is left after diacritics are removed.
		var result = await _service.AddAsync(Add("́"));

		AssertFailure(result, ResultErrorKind.Validation, ErrorCodes.Word.InvalidValue);
	}

	[Fact]
	public async Task Add_RejectsMissingEntries()
	{
		var none = await _service.AddAsync(new AddWordRequest("word", [], 1, 2));
		var nothing = await _service.AddAsync(new AddWordRequest("word", null!, 1, 2));

		AssertFailure(none, ResultErrorKind.Validation, ErrorCodes.Word.InvalidTranslation);
		AssertFailure(nothing, ResultErrorKind.Validation, ErrorCodes.Word.InvalidTranslation);
	}

	public static TheoryData<WordTranslationDto?> InvalidEntries => new()
	{
		null,
		new WordTranslationDto(""),
		new WordTranslationDto("  "),
		new WordTranslationDto(new string('x', ValidationLimits.TranslationLength + 1)),
		new WordTranslationDto("text", (TranslationKind)99),
	};

	[Theory]
	[MemberData(nameof(InvalidEntries))]
	public async Task Add_RejectsInvalidEntry(WordTranslationDto? entry)
	{
		var result = await _service.AddAsync(Add("word", new WordTranslationDto("ok"), entry!));

		AssertFailure(result, ResultErrorKind.Validation, ErrorCodes.Word.InvalidTranslation);
	}

	[Fact]
	public async Task Add_RequiresAtLeastOneTranslation()
	{
		var result = await _service.AddAsync(Add("word", new WordTranslationDto("hint", TranslationKind.Explanation)));

		AssertFailure(result, ResultErrorKind.Validation, ErrorCodes.Word.TranslationRequired);
	}

	public static TheoryData<Exception, ResultErrorKind, string?> AddFailures => new()
	{
		{ new DuplicateKeyException("dup"), ResultErrorKind.Conflict, ErrorCodes.Word.AlreadyExists },
		{ new EntityNotFoundException("gone"), ResultErrorKind.NotFound, ErrorCodes.Dictionary.NotFound },
		{ new DomainValidationException("bad"), ResultErrorKind.Validation, null },
	};

	[Theory]
	[MemberData(nameof(AddFailures))]
	public async Task Add_TranslatesRepositoryFailures(Exception exception, ResultErrorKind kind, string? code)
	{
		_repository.AddAsync(Arg.Any<AddWordRequest>(), Arg.Any<string>()).ThrowsAsync(exception);

		AssertFailure(await _service.AddAsync(Add()), kind, code);
	}

	[Fact]
	public async Task Add_LetsUnexpectedErrorsPropagate()
	{
		_repository.AddAsync(Arg.Any<AddWordRequest>(), Arg.Any<string>()).ThrowsAsync(new TimeoutException());

		await Assert.ThrowsAsync<TimeoutException>(() => _service.AddAsync(Add()));
	}

	[Fact]
	public async Task Update_Succeeds()
	{
		_repository.UpdateAsync(Arg.Any<UpdateWordRequest>(), "word").Returns(true);

		Assert.True((await _service.UpdateAsync(Update())).Successful);
	}

	[Fact]
	public async Task Update_ReportsMissingWord()
	{
		_repository.UpdateAsync(Arg.Any<UpdateWordRequest>(), Arg.Any<string>()).Returns(false);

		AssertFailure(await _service.UpdateAsync(Update()), ResultErrorKind.NotFound, ErrorCodes.Word.NotFound);
	}

	[Fact]
	public async Task Update_RequiresVersion()
	{
		AssertFailure(await _service.UpdateAsync(Update(default(DateTime))), ResultErrorKind.Validation, ErrorCodes.Word.VersionRequired);
		await _repository.DidNotReceiveWithAnyArgs().UpdateAsync(default!, default!);
	}

	[Fact]
	public async Task Update_ValidatesBeforeSaving()
	{
		AssertFailure(await _service.UpdateAsync(Update(value: " ")), ResultErrorKind.Validation, ErrorCodes.Word.InvalidValue);
	}

	public static TheoryData<Exception, string> UpdateFailures => new()
	{
		{ new DuplicateKeyException("dup"), ErrorCodes.Word.AlreadyExists },
		{ new StaleWordException(), ErrorCodes.Word.Stale },
	};

	[Theory]
	[MemberData(nameof(UpdateFailures))]
	public async Task Update_TranslatesConflicts(Exception exception, string code)
	{
		_repository.UpdateAsync(Arg.Any<UpdateWordRequest>(), Arg.Any<string>()).ThrowsAsync(exception);

		AssertFailure(await _service.UpdateAsync(Update()), ResultErrorKind.Conflict, code);
	}

	[Fact]
	public async Task Delete_SucceedsWhenARowWasRemoved()
	{
		_repository.DeleteAsync(5, 1).Returns(1);

		Assert.True((await _service.DeleteAsync(5, 1)).Successful);
	}

	[Fact]
	public async Task Delete_ReportsMissingWord()
	{
		AssertFailure(await _service.DeleteAsync(5, 1), ResultErrorKind.NotFound, ErrorCodes.Word.NotFound);

		_repository.DeleteAsync(6, 1).ThrowsAsync(new EntityNotFoundException("gone"));
		AssertFailure(await _service.DeleteAsync(6, 1), ResultErrorKind.NotFound, ErrorCodes.Word.NotFound);
	}

	[Fact]
	public async Task Queries_ArePassedThrough()
	{
		var word = new WordDto { Id = 1 };
		var page = new PagedResult<WordDto>([word], 1, 1, 10);
		var request = new GetWordsPagedRequest { UserId = 1 };
		_repository.GetByIdAsync(1, 2).Returns(word);
		_repository.GetAllAsync(2, 3).Returns([word]);
		_repository.GetPagedAsync(request).Returns(page);

		Assert.Same(word, await _service.GetByIdAsync(1, 2));
		Assert.Same(word, Assert.Single(await _service.GetAllAsync(2, 3)));
		Assert.Same(page, await _service.GetPagedAsync(request));
	}

	private static void AssertFailure(IResult result, ResultErrorKind kind, string? code)
	{
		Assert.False(result.Successful);
		Assert.Equal(kind, result.ErrorKind);
		Assert.Equal(code, result.ErrorCode);
		Assert.NotEmpty(result.ErrorMessage);
	}
}
