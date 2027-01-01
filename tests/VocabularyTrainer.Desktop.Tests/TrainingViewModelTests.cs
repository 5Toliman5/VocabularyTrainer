using Microsoft.Extensions.DependencyInjection;
using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.SampleData;
using VocabularyTrainer.Presentation;

namespace VocabularyTrainer.Desktop.Tests;

/// <summary>The sitting itself, with the real <c>WordTrainerService</c> and no screen.</summary>
public sealed class TrainingViewModelTests
{
	private const int Weighted = 1;
	private const int Scheduled = 2;
	private const int DoneForToday = 3;
	private const int Empty = 5;

	private readonly FakeBackend _backend = new();
	private readonly Answers _answers = new();
	private readonly Movements _stage = new();

	private async Task<TrainingViewModel> OpenAsync(int deck)
	{
		var services = Headless.Services(_backend, list => list.AddScoped<IDialogs>(_ => _answers));
		var model = services.CreateScope().ServiceProvider.GetRequiredService<TrainingViewModel>();
		model.Stage = _stage;
		await model.EnterAsync();
		await model.SelectDeckAsync(deck);
		return model;
	}

	[Fact]
	public async Task Flip_RevealsTheGradesOfTheAlgorithm()
	{
		var model = await OpenAsync(Scheduled);

		await model.GradeAsync(ReviewGrade.Good);
		Assert.Empty(_backend.Reviews);

		await model.FlipAsync();
		Assert.True(model.Revealed);
		Assert.Equal(4, model.Grades.Count);

		await model.GradeAsync(ReviewGrade.Hard);
		var review = Assert.Single(_backend.Reviews);
		Assert.Equal((ReviewGrade.Hard, true, GradeSource.Chosen), (review.Grade, review.AnswerShown, review.GradeSource));
	}

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public async Task ThrowingTheCard_RecordsGoodNotEasy(bool revealed)
	{
		var model = await OpenAsync(Scheduled);
		if (revealed)
			await model.FlipAsync();

		await model.DiscardAsync();

		var review = Assert.Single(_backend.Reviews);
		Assert.Equal((ReviewGrade.Good, revealed, GradeSource.Quick), (review.Grade, review.AnswerShown, review.GradeSource));
	}

	[Fact]
	public async Task Remember_WithoutTheAnswer_RecordsGood()
	{
		var model = await OpenAsync(Scheduled);

		await model.RememberAsync();

		Assert.Equal(ReviewGrade.Good, Assert.Single(_backend.Reviews).Grade);
	}

	[Fact]
	public async Task Remember_AfterTheAnswer_RecordsGood()
	{
		var model = await OpenAsync(Scheduled);
		await model.FlipAsync();

		await model.RememberAsync();

		Assert.Equal(ReviewGrade.Good, Assert.Single(_backend.Reviews).Grade);
	}

	[Fact]
	public async Task Undo_BringsTheCardBackAndTakesTheReviewAway()
	{
		var model = await OpenAsync(Weighted);
		var first = model.Current!.Id;
		await model.RememberAsync();

		await model.UndoAsync();

		Assert.Equal(first, model.Current!.Id);
		Assert.Equal(0, model.PileCount);
		Assert.Empty(_backend.Reviews);
		Assert.Equal("back", _stage.Last);
	}

	[Fact]
	public async Task Delete_IsRefusedWithoutAYes()
	{
		var model = await OpenAsync(Weighted);
		var word = model.Current!.Id;
		var words = _backend.Words.Count;
		_answers.Yes = false;

		await model.DeleteAsync();

		Assert.Equal(word, model.Current!.Id);
		Assert.Equal(words, _backend.Words.Count);

		_answers.Yes = true;
		await model.DeleteAsync();

		Assert.NotEqual(word, model.Current!.Id);
		Assert.Equal(words - 1, _backend.Words.Count);
	}

	[Fact]
	public async Task FinishedDeck_OffersEarlyPractice()
	{
		var model = await OpenAsync(DoneForToday);
		Assert.Null(model.Current);
		Assert.True(model.Empty!.CanPracticeNow);

		await model.PracticeNowAsync();

		Assert.NotNull(model.Current);
		Assert.Null(model.Empty);
	}

	[Fact]
	public async Task EmptyDeck_OffersToAddWords()
	{
		var model = await OpenAsync(Empty);

		Assert.True(model.Empty!.CanAddWord);
		Assert.False(model.Empty.CanPracticeNow);
	}

	[Fact]
	public async Task LostServer_KeepsTheCardAndSaysSo()
	{
		var model = await OpenAsync(Weighted);
		var word = model.Current!.Id;
		_backend.Unreachable = true;

		await model.RememberAsync();

		Assert.Equal(word, model.Current!.Id);
		Assert.Equal(0, model.PileCount);
		Assert.NotEmpty(_answers.Errors);
	}

	private sealed class Answers : IDialogs
	{
		public bool Yes { get; set; } = true;
		public List<string> Errors { get; } = [];

		public Task<bool> ConfirmAsync(string title, string message, string action) => Task.FromResult(Yes);
		public Task<(bool Confirmed, bool Skip)> ConfirmSkippableAsync(string title, string message, string action) => Task.FromResult((Yes, false));
		public void ShowError(string message) => Errors.Add(message);
		public void ShowInfo(string message) { }
	}

	private sealed class Movements : ITrainingStage
	{
		public string Last { get; private set; } = "";

		private Task Done(string movement)
		{
			Last = movement;
			return Task.CompletedTask;
		}

		public Task DealAsync(WordDto card) => Done("deal");
		public Task FlipAsync() => Done("flip");
		public Task DiscardAsync(WordDto card) => Done("discard");
		public Task RecycleAsync() => Done("recycle");
		public Task DestroyAsync(WordDto card) => Done("destroy");
		public Task TakeBackAsync(WordDto? current, WordDto returning) => Done("back");
		public void Clear() => Last = "clear";
	}
}
