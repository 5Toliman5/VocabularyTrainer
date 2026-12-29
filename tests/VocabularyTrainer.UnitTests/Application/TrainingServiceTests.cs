using global::Common;
using global::Common.Wrappers;
using NSubstitute.ExceptionExtensions;
using VocabularyTrainer.Application.Services;
using VocabularyTrainer.Application.Services.Algorithms;
using VocabularyTrainer.Domain.Exceptions;
using VocabularyTrainer.Domain.Models;
using VocabularyTrainer.Domain.Repositories;
using VocabularyTrainer.Domain.Services;

namespace VocabularyTrainer.UnitTests.ApplicationTests;

public class TrainingServiceTests
{
	private const int User = 1;

	private readonly IDictionaryRepository _dictionaries = Substitute.For<IDictionaryRepository>();
	private readonly IWordRepository _words = Substitute.For<IWordRepository>();
	private readonly ITrainingReviewRepository _reviews = Substitute.For<ITrainingReviewRepository>();
	private readonly IWordTrainingAlgorithm _plain = Substitute.For<IWordTrainingAlgorithm>();
	private readonly IScheduledTrainingAlgorithm _scheduled = Substitute.For<IScheduledTrainingAlgorithm>();
	private readonly TrainingService _service;
	private readonly Dictionary<int, int> _wordDecks = [];

	public TrainingServiceTests()
	{
		_plain.Info.Returns(new AlgorithmInfo("Plain", "A", "d", AlgorithmCost.Free, [ReviewGrade.Again, ReviewGrade.Good]));
		_scheduled.Info.Returns(new AlgorithmInfo("Scheduled", "B", "d", AlgorithmCost.Free, [ReviewGrade.Easy]));

		var registry = new TrainingAlgorithmRegistry([_plain, _scheduled]);

		_words.GetByIdsAsync(User, Arg.Any<IReadOnlyCollection<int>>()).Returns(call =>
			call.Arg<IReadOnlyCollection<int>>()
				.Where(_wordDecks.ContainsKey)
				.OrderByDescending(id => id)
				.Select(id => new WordDto { Id = id, DictionaryId = _wordDecks[id] })
				.ToList());

		_service = new TrainingService(registry, _dictionaries, _words, _reviews);
	}

	private void Decks(params DictionaryDto[] decks)
	{
		_dictionaries.GetAllAsync(User).Returns(decks.ToList());

		foreach (var deck in decks)
		{
			_dictionaries.GetByIdAsync(deck.Id, User).Returns(deck);
		}
	}

	private static DictionaryDto Deck(int id, string algorithm) => new(id, $"d{id}", null, algorithm);

	private void Candidates(IWordTrainingAlgorithm algorithm, int deck, params int[] ids)
	{
		foreach (var id in ids) _wordDecks[id] = deck;

		algorithm.GetCandidateIdsAsync(User, deck, Arg.Any<int>(), Arg.Any<DateTime>(), TargetKind.Recognition)
			.Returns(call => ids.Take(call.ArgAt<int>(2)).ToList());
	}

	[Theory]
	[InlineData(0)]
	[InlineData(-1)]
	[InlineData(ValidationLimits.MaxCandidateLimit + 1)]
	public async Task GetCandidates_RejectsLimitOutOfRange(int limit)
	{
		var result = await _service.GetCandidatesAsync(User, DictionaryScope.All, limit);

		Assert.Equal(ErrorCodes.Training.InvalidLimit, result.ErrorCode);
		Assert.Equal(ResultErrorKind.Validation, result.ErrorKind);
	}

	[Fact]
	public async Task GetCandidates_SingleDeck_KeepsAlgorithmOrderAndAnnotatesCards()
	{
		Decks(Deck(10, "Plain"));
		Candidates(_plain, 10, 3, 1, 2);

		var result = await _service.GetCandidatesAsync(User, DictionaryScope.Single(10), 25);

		Assert.Equal([3, 1, 2], result.Value.Select(card => card.Id));
		Assert.All(result.Value, card =>
		{
			Assert.Equal("Plain", card.AlgorithmCode);
			Assert.Equal([ReviewGrade.Again, ReviewGrade.Good], card.SupportedGrades!);
		});
	}

	[Fact]
	public async Task GetCandidates_AllDecks_MergesRoundRobinUpToTheLimit()
	{
		Decks(Deck(10, "Plain"), Deck(20, "Scheduled"), Deck(30, "Missing"));
		Candidates(_plain, 10, 1, 2, 3, 4);
		Candidates(_scheduled, 20, 11, 12);

		var result = await _service.GetCandidatesAsync(User, DictionaryScope.All, 5);
		var ids = result.Value.Select(card => card.Id).ToList();

		Assert.Equal(5, ids.Count);
		Assert.Equal(2, ids.Count(id => id > 10));
		Assert.Equal(ids.Where(id => id < 10).Order(), ids.Where(id => id < 10));
		Assert.NotEqual(ids[0] > 10, ids[1] > 10);
	}

	[Fact]
	public async Task GetCandidates_AllDecks_StopsAskingOnceEnoughDecksAnswered()
	{
		Decks(Deck(10, "Plain"), Deck(20, "Plain"));
		Candidates(_plain, 10, 1);
		Candidates(_plain, 20, 2);

		var result = await _service.GetCandidatesAsync(User, DictionaryScope.All, 1);

		Assert.Single(result.Value);
		Assert.Single(_plain.ReceivedCalls(), call => call.GetMethodInfo().Name == nameof(IWordTrainingAlgorithm.GetCandidateIdsAsync));
	}

	[Fact]
	public async Task GetCandidates_SkipsEmptyDecksAndUnloadedWords()
	{
		Decks(Deck(10, "Plain"), Deck(20, "Scheduled"));
		_plain.GetCandidateIdsAsync(User, 10, 25, Arg.Any<DateTime>(), TargetKind.Recognition).Returns([]);
		Candidates(_scheduled, 20, 5);
		_scheduled.GetCandidateIdsAsync(User, 20, 25, Arg.Any<DateTime>(), TargetKind.Recognition).Returns([99, 5, 6]);
		_wordDecks[6] = 777; // moved to a deck outside the selection

		var result = await _service.GetCandidatesAsync(User, DictionaryScope.All, 25);

		Assert.Equal(5, Assert.Single(result.Value).Id);
	}

	[Fact]
	public async Task GetCandidates_Early_UsesOnlyScheduledAlgorithmsOrderedById()
	{
		Decks(Deck(10, "Plain"), Deck(20, "Scheduled"), Deck(30, "Scheduled"));
		_wordDecks[8] = 20;
		_wordDecks[9] = 30;
		_wordDecks[12] = 20;
		_scheduled.GetEarlyCandidateIdsAsync(User, 20, 2, 4, TargetKind.Recognition).Returns([8, 12]);
		_scheduled.GetEarlyCandidateIdsAsync(User, 30, 2, 4, TargetKind.Recognition).Returns([9]);

		var result = await _service.GetCandidatesAsync(User, DictionaryScope.All, 2, includeEarly: true, afterWordId: 4);

		Assert.Equal([8, 9], result.Value.Select(card => card.Id));
		Assert.DoesNotContain(_plain.ReceivedCalls(), call => call.GetMethodInfo().Name == nameof(IWordTrainingAlgorithm.GetCandidateIdsAsync));
	}

	[Fact]
	public async Task GetCandidates_ReportsMissingDeckAndUnknownAlgorithm()
	{
		Decks(Deck(10, "Missing"));

		var missing = await _service.GetCandidatesAsync(User, DictionaryScope.Single(99), 5);
		var unknown = await _service.GetCandidatesAsync(User, DictionaryScope.Single(10), 5);

		Assert.Equal(ResultErrorKind.NotFound, missing.ErrorKind);
		Assert.Equal(ResultErrorKind.Validation, unknown.ErrorKind);
	}

	[Fact]
	public async Task GetStatus_CombinesTheScheduledDecks()
	{
		var early = new DateTime(2030, 1, 1);
		var dayStart = new DateTime(2029, 12, 31, 22, 0, 0, DateTimeKind.Utc);
		Decks(Deck(10, "Plain"), Deck(20, "Scheduled"), Deck(30, "Scheduled"), Deck(40, "Missing"), Deck(50, "Scheduled"));
		_scheduled.GetNextDueAtAsync(User, 20, TargetKind.Recognition).Returns(early.AddDays(3));
		_scheduled.GetNextDueAtAsync(User, 30, TargetKind.Recognition).Returns(early);
		_scheduled.GetNextDueAtAsync(User, 50, TargetKind.Recognition).Returns((DateTime?)null);
		_scheduled.GetQueueCountsAsync(User, 20, dayStart, TargetKind.Recognition).Returns((2, 1));
		_scheduled.GetQueueCountsAsync(User, 30, dayStart, TargetKind.Recognition).Returns((3, 4));
		_reviews.CountSinceAsync(User, null, dayStart, TargetKind.Recognition).Returns(7);

		var all = (await _service.GetStatusAsync(User, DictionaryScope.All, dayStart)).Value;
		var single = (await _service.GetStatusAsync(User, DictionaryScope.Single(20), dayStart)).Value;
		var plain = (await _service.GetStatusAsync(User, DictionaryScope.Single(10), dayStart)).Value;

		Assert.Equal(new TrainingStatus(early, 5, 5, 7), all);
		Assert.Equal((early.AddDays(3), 2, 1), (single.NextDueAt, single.DueCount, single.NewCount));
		Assert.Null(plain.NextDueAt);
	}

	[Fact]
	public async Task GetStatus_ReportsForeignDeck()
	{
		Decks();

		var result = await _service.GetStatusAsync(User, DictionaryScope.Single(5));

		Assert.Equal(ErrorCodes.Dictionary.NotFound, result.ErrorCode);
	}

	[Theory]
	[InlineData(UndoOutcome.Undone, null, ResultErrorKind.Unknown)]
	[InlineData(UndoOutcome.NotFound, ErrorCodes.Training.ReviewNotFound, ResultErrorKind.NotFound)]
	[InlineData(UndoOutcome.Unavailable, ErrorCodes.Training.UndoUnavailable, ResultErrorKind.Conflict)]
	public async Task UndoReview_TranslatesTheOutcome(UndoOutcome outcome, string? code, ResultErrorKind kind)
	{
		var id = Guid.NewGuid();
		_reviews.UndoAsync(User, id, Arg.Any<Func<string, int, string, TargetKind, Task>>()).Returns(outcome);

		var result = await _service.UndoReviewAsync(User, id);

		Assert.Equal(code is null, result.Successful);
		if (code is not null) Assert.Equal((code, kind), (result.ErrorCode, result.ErrorKind));
	}

	[Fact]
	public async Task UndoReview_RestoresThroughTheRecordedAlgorithm()
	{
		_reviews.UndoAsync(User, Arg.Any<Guid>(), Arg.Any<Func<string, int, string, TargetKind, Task>>())
			.Returns(async call =>
			{
				await call.Arg<Func<string, int, string, TargetKind, Task>>()("Plain", 5, "before", TargetKind.Recognition);
				return UndoOutcome.Undone;
			});

		await _service.UndoReviewAsync(User, Guid.NewGuid());

		await _plain.Received(1).RestoreStateAsync(5, "before", TargetKind.Recognition);
	}

	[Fact]
	public async Task AnUnknownTarget_IsRefused()
	{
		var target = (TargetKind)7;

		var candidates = await _service.GetCandidatesAsync(User, DictionaryScope.All, 5, target: target);
		var status = await _service.GetStatusAsync(User, DictionaryScope.All, target: target);
		var review = await _service.ApplyReviewAsync(new ReviewWordRequest(1, User, 10, ReviewGrade.Good, Target: target));

		Assert.All(new[] { candidates.ErrorCode, status.ErrorCode, review.ErrorCode },
			code => Assert.Equal(ErrorCodes.Training.InvalidTarget, code));
	}

	[Fact]
	public async Task GetSupportedGrades_ReturnsGradesOfTheDecksAlgorithm()
	{
		Decks(Deck(10, "Scheduled"));

		var result = await _service.GetSupportedGradesAsync(10, User);
		var missing = await _service.GetSupportedGradesAsync(11, User);

		Assert.Equal([ReviewGrade.Easy], result.Value);
		Assert.Equal(ResultErrorKind.NotFound, missing.ErrorKind);
	}

	private void ReviewRunsWith(string algorithmCode, List<bool>? committed = null)
	{
		_reviews.ApplyOnceAsync(Arg.Any<ReviewWordRequest>(), Arg.Any<Func<string, Task<string>>>())
			.Returns(async call => committed?.Add(await call.Arg<Func<string, Task<string>>>()(algorithmCode) is not null));
	}

	private static ReviewWordRequest Review(ReviewGrade grade = ReviewGrade.Good, Guid? id = null) => new(5, User, 10, grade, id);

	[Fact]
	public async Task ApplyReview_RunsTheAlgorithmForTheWord()
	{
		_plain.CaptureStateAsync(5, TargetKind.Recognition).Returns("before");
		List<bool> committed = [];
		ReviewRunsWith("Plain", committed);

		var result = await _service.ApplyReviewAsync(Review(id: Guid.NewGuid()));

		Assert.True(result.Successful);
		Assert.Equal([true], committed);
		await _plain.Received(1).ApplyReviewAsync(5, ReviewGrade.Good, TargetKind.Recognition);
	}

	[Theory]
	[InlineData("Plain", ReviewGrade.Easy, ErrorCodes.Training.InvalidGrade)]
	[InlineData("Missing", ReviewGrade.Good, ErrorCodes.Training.UnknownAlgorithm)]
	public async Task ApplyReview_RejectsAndRollsBack(string algorithm, ReviewGrade grade, string code)
	{
		List<bool> committed = [];
		ReviewRunsWith(algorithm, committed);

		var result = await _service.ApplyReviewAsync(Review(grade));

		Assert.Equal(code, result.ErrorCode);
		Assert.Equal(ResultErrorKind.Validation, result.ErrorKind);
		Assert.Equal([false], committed);
		await _plain.DidNotReceiveWithAnyArgs().ApplyReviewAsync(default!, default, TargetKind.Recognition);
	}

	[Fact]
	public async Task ApplyReview_RejectsEmptyReviewId()
	{
		var result = await _service.ApplyReviewAsync(Review(id: Guid.Empty));

		Assert.Equal(ErrorCodes.Training.InvalidReviewId, result.ErrorCode);
		await _reviews.DidNotReceiveWithAnyArgs().ApplyOnceAsync(default!, default!);
	}

	public static TheoryData<Exception, ResultErrorKind, string> ReviewFailures => new()
	{
		{ new EntityNotFoundException("gone"), ResultErrorKind.NotFound, ErrorCodes.Word.NotFound },
		{ new DuplicateKeyException("reuse"), ResultErrorKind.Conflict, ErrorCodes.Training.ReviewConflict },
	};

	[Theory]
	[MemberData(nameof(ReviewFailures))]
	public async Task ApplyReview_TranslatesRepositoryFailures(Exception exception, ResultErrorKind kind, string code)
	{
		_reviews.ApplyOnceAsync(Arg.Any<ReviewWordRequest>(), Arg.Any<Func<string, Task<string>>>()).ThrowsAsync(exception);

		var result = await _service.ApplyReviewAsync(Review());

		Assert.Equal(kind, result.ErrorKind);
		Assert.Equal(code, result.ErrorCode);
	}
}
