using global::Common.Wrappers;
using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.Client.Core.Services;

namespace VocabularyTrainer.UnitTests.ClientCoreTests;

public class WordTrainerServiceTests
{
	private readonly IWordsClient _words = Substitute.For<IWordsClient>();
	private readonly ITrainingClient _training = Substitute.For<ITrainingClient>();
	private readonly WordTrainerService _service;

	public WordTrainerServiceTests()
	{
		_service = new WordTrainerService(_words, _training);
		_training.GetCandidatesAsync(default, default, default, default).ReturnsForAnyArgs([]);
		_training.ApplyReviewAsync(default!).ReturnsForAnyArgs(Result.Success());
	}

	private static WordDto Card(int id) => new() { Id = id, DictionaryId = 2 };

	private void Batches(params int[][] batches)
	{
		var lists = batches.Select(batch => batch.Select(Card).ToList()).ToArray();

		_training.GetCandidatesAsync(Arg.Any<DictionaryScope>(), Arg.Any<int>())
			.Returns(lists[0], lists.Skip(1).ToArray());
	}

	[Fact]
	public async Task PeekNextWord_IsTheOneAfterTheCurrentCard()
	{
		Batches([1, 2]);

		await _service.GetNewWordAsync();
		Assert.Equal(2, _service.PeekNextWord()!.Id);
		await _service.GetNewWordAsync();
		Assert.Null(_service.PeekNextWord());
	}

	[Fact]
	public async Task GetNewWord_WalksTheBatchAndReloadsWhenItRunsOut()
	{
		Batches([1, 2], [3]);

		Assert.Equal(1, (await _service.GetNewWordAsync())!.Id);
		Assert.Equal(2, _service.GetWordsCount());
		Assert.Equal(2, (await _service.GetNewWordAsync())!.Id);
		Assert.Equal(3, (await _service.GetNewWordAsync())!.Id);
		Assert.Equal(3, _service.GetCurrentWord()!.Id);
		await _training.Received(2).GetCandidatesAsync(DictionaryScope.All, WordConstants.DefaultCandidateBatchSize);
	}

	[Fact]
	public async Task GetNewWord_ReturnsNullWhenThereIsNothing()
	{
		Assert.Null(await _service.GetNewWordAsync());
		Assert.Null(_service.GetCurrentWord());
	}

	[Fact]
	public async Task SetScope_DropsTheSessionOnlyWhenItChanges()
	{
		Batches([1, 2]);
		await _service.GetNewWordAsync();

		Assert.False(_service.SetScope(DictionaryScope.All));
		Assert.NotNull(_service.GetCurrentWord());
		Assert.True(_service.SetScope(DictionaryScope.Single(5)));
		Assert.Null(_service.GetCurrentWord());
		Assert.Equal(0, _service.GetWordsCount());
	}

	[Fact]
	public async Task ResetWords_DropsQueueAndCurrentWord()
	{
		Batches([1, 2]);
		await _service.GetNewWordAsync();

		_service.ResetWords();

		Assert.Null(_service.GetCurrentWord());
		Assert.Equal(0, _service.GetWordsCount());
	}

	[Fact]
	public async Task EarlyPractice_PagesThroughEveryCardAndEndsOnce()
	{
		var first = Enumerable.Range(1, 200).Select(Card).ToList();
		_training.GetCandidatesAsync(DictionaryScope.All, 200, true, 0).Returns(first);
		_training.GetCandidatesAsync(DictionaryScope.All, 200, true, 200).Returns([Card(201)]);

		await _service.StartEarlyPracticeAsync();

		Assert.Equal(201, _service.GetWordsCount());
		for (var i = 1; i <= 201; i++) Assert.Equal(i, (await _service.GetNewWordAsync())!.Id);

		Assert.Null(await _service.GetNewWordAsync());
		await _training.DidNotReceive().GetCandidatesAsync(DictionaryScope.All, WordConstants.DefaultCandidateBatchSize);
		Assert.Null(await _service.GetNewWordAsync());
		await _training.Received(1).GetCandidatesAsync(DictionaryScope.All, WordConstants.DefaultCandidateBatchSize);
	}

	[Fact]
	public async Task Review_SendsTheCurrentCardAndReusesTheIdOnRetry()
	{
		Batches([1, 2]);
		List<ReviewWordRequest> sent = [];
		_training.ApplyReviewAsync(Arg.Do<ReviewWordRequest>(sent.Add)).Returns(Result.Failure("x"), Result.Success(), Result.Success());

		Assert.True((await _service.ReviewCurrentWordAsync(ReviewGrade.Good)).Successful);
		await _service.GetNewWordAsync();
		await _service.ReviewCurrentWordAsync(ReviewGrade.Good);
		await _service.ReviewCurrentWordAsync(ReviewGrade.Good);
		await _service.GetNewWordAsync();
		await _service.ReviewCurrentWordAsync(ReviewGrade.Again);

		Assert.Equal(3, sent.Count);
		Assert.Equal((1, 2, ReviewGrade.Good), (sent[0].WordId, sent[0].DictionaryId, sent[0].Grade));
		Assert.NotEqual(Guid.Empty, sent[0].ReviewId);
		Assert.Equal(sent[0].ReviewId, sent[1].ReviewId);
		Assert.NotEqual(sent[0].ReviewId, sent[2].ReviewId);
	}

	[Theory]
	[InlineData(null, 2, 0)]
	[InlineData(2, 2, 0)]
	[InlineData(3, 2, 2)]
	public async Task AddWord_ClearsTheQueueWhenTheDeckIsTrained(int? scope, int deck, int remaining)
	{
		_service.SetScope(DictionaryScope.FromNullableId(scope));
		Batches([1, 2]);
		await _service.LoadWordsAsync();
		_words.AddAsync(Arg.Any<AddWordRequest>()).Returns(Result<int>.Success(9));

		var result = await _service.AddWordAsync(new AddWordRequest("w", [], deck));

		Assert.True(result.Successful);
		Assert.Equal(remaining, _service.GetWordsCount());
	}

	[Fact]
	public async Task AddWord_PassesFailuresThrough()
	{
		_words.AddAsync(Arg.Any<AddWordRequest>())
			.Returns(Result<int>.Failure("dup", ResultErrorKind.Conflict, "word.already_exists"));

		var result = await _service.AddWordAsync(new AddWordRequest("w", [], 1));

		Assert.Equal((ResultErrorKind.Conflict, "word.already_exists"), (result.ErrorKind, result.ErrorCode));
	}

	[Theory]
	[InlineData(ResultErrorKind.Unknown, true)]
	[InlineData(ResultErrorKind.NotFound, true)]
	[InlineData(ResultErrorKind.Validation, false)]
	public async Task DeleteCurrentWord_RemovesUnlessTheServerRefused(ResultErrorKind kind, bool removed)
	{
		Batches([1, 2]);
		await _service.GetNewWordAsync();
		_words.DeleteAsync(1).Returns(kind == ResultErrorKind.Unknown ? Result.Success() : Result.Failure("x", kind));

		var result = await _service.DeleteCurrentWordAsync();

		Assert.Equal(removed, result.Successful);
		Assert.Equal(removed, _service.GetCurrentWord() is null);
		Assert.Equal(removed ? 1 : 2, _service.GetWordsCount());
	}

	[Fact]
	public async Task DeleteCurrentWord_WithoutACardDoesNothing()
	{
		Assert.True((await _service.DeleteCurrentWordAsync()).Successful);
		await _words.DidNotReceiveWithAnyArgs().DeleteAsync(default);
	}

	[Fact]
	public async Task GetStatus_UsesTheCurrentScope()
	{
		var status = new TrainingStatus(DateTime.UtcNow, 1, 2, 3);
		_service.SetScope(DictionaryScope.Single(4));
		_training.GetStatusAsync(DictionaryScope.Single(4)).Returns(status);

		Assert.Equal(status, await _service.GetStatusAsync());
	}

	[Fact]
	public async Task ForgottenScheduledCard_ComesBackInTheSameBatch()
	{
		_training.GetCandidatesAsync(Arg.Any<DictionaryScope>(), Arg.Any<int>())
			.Returns([Card(1) with { RepeatGrades = [ReviewGrade.Again] }, Card(2)], new List<WordDto>());
		await _service.GetNewWordAsync();

		await _service.ReviewCurrentWordAsync(ReviewGrade.Again);

		Assert.Equal(2, (await _service.GetNewWordAsync())!.Id);
		Assert.Equal(1, (await _service.GetNewWordAsync())!.Id);
		Assert.Null(await _service.GetNewWordAsync());
	}

	[Theory]
	[InlineData(ReviewGrade.Good)]
	[InlineData(ReviewGrade.Again)]
	public async Task Undo_ReturnsTheAnsweredCardAsCurrent(ReviewGrade grade)
	{
		_training.GetCandidatesAsync(Arg.Any<DictionaryScope>(), Arg.Any<int>())
			.Returns([Card(1) with { RepeatGrades = [ReviewGrade.Again] }, Card(2)], new List<WordDto>());
		_training.UndoReviewAsync(default).ReturnsForAnyArgs(Result.Success());
		await _service.GetNewWordAsync();
		await _service.ReviewCurrentWordAsync(grade);
		await _service.GetNewWordAsync();

		var result = await _service.UndoReviewAsync();

		Assert.True(result.Successful);
		Assert.False(_service.CanUndo);
		Assert.Equal(1, _service.GetCurrentWord()!.Id);
		Assert.Equal(2, _service.GetWordsCount());
		Assert.Equal(2, (await _service.GetNewWordAsync())!.Id);
	}

	[Fact]
	public async Task Undo_RejectedByTheServer_DropsTheHistory()
	{
		Batches([1, 2]);
		_training.UndoReviewAsync(default).ReturnsForAnyArgs(Result.Failure("late", ResultErrorKind.Conflict));
		await _service.GetNewWordAsync();
		await _service.ReviewCurrentWordAsync(ReviewGrade.Good);

		var result = await _service.UndoReviewAsync();

		Assert.False(result.Successful);
		Assert.False(_service.CanUndo);
	}

}
